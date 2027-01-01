using System.Numerics;
using System.Runtime.InteropServices;
using Meitou.Data.World;
using Meitou.Game.Rendering.Gpu;
using Meitou.Game.Rendering.Objects;


namespace KenshiPatchesAndFixesMeitou.Lamps;

/// <summary>
/// One lamp's picture: its place in the texture, and what the picture was made of.
/// </summary>
sealed class LampTile
{
    /// <summary>
    /// Its place in the texture; -1 while it has none.
    /// </summary>
    public volatile int Slot = -1;

    /// <summary>
    /// What the last picture was made of (<see cref="LampTracer"/>; its thread only); 0 none.
    /// </summary>
    public long Mark;

    /// <summary>
    /// Whether a finished picture waits for its upload: set by the tracer, cleared by the render thread.
    /// </summary>
    public volatile bool Waiting;

    /// <summary>
    /// The last frame the lamp was lit near the camera.
    /// </summary>
    public long Used;

    /// <summary>
    /// Where a carried lamp was last seen.
    /// </summary>
    public Vector3 Position;
}

/// <summary>
/// The pictures of one world's lamps (<see cref="LampTracer"/>) in a texture, which takes the place of the client's empty one
/// (<c>WorldLamps._noTiles</c>, read while the traced lamp shadows are off). Render thread only, but for the tracer's own thread.
/// </summary>
sealed class LampTiles : IDisposable
{
    /// <summary>
    /// The texture's side: room for 1,024 lamps, as many as the client lights.
    /// </summary>
    const int AtlasSide = 4096, PerRow = AtlasSide / LampTracer.Side, Slots = PerRow * PerRow;

    /// <summary>
    /// The unit the lighting text gives a tile's place in (the client's <c>LAMP_TILE_UNIT</c>), and its places per row.
    /// </summary>
    const int Unit = 64, UnitsPerRow = 128;

    /// <summary>
    /// Pictures uploaded in one frame, at most; milliseconds between two looks at the walls; how far (units) round the camera walls count.
    /// </summary>
    const int UploadsPerFrame = 8, LookEvery = 150, WallRange = 6000;

    /// <summary>
    /// How far a carried lamp may go between two frames and still be the same one.
    /// </summary>
    const float CarriedStep = 80;

    readonly WorldLamps _lamps;
    readonly GpuTexture _atlas, _empty;
    readonly Dictionary<(Vector3 Position, float Reach, Vector3 Direction), LampTile> _standing = [];
    readonly List<LampTile> _carried = [];
    readonly Stack<int> _free = new(Enumerable.Range(0, Slots).Reverse());
    readonly CancellationTokenSource _stop = new();

    /// <summary>
    /// What one look reads, used again by the next: a new look starts only after the last one ended.
    /// </summary>
    readonly List<LampView> _views = [];
    readonly List<Wall> _walls = [];

    LampTracer? _tracer;
    Task? _look;
    long _frame, _lastLook;

    public LampTiles(WorldLamps lamps)
    {
        _lamps = lamps;
        _atlas = lamps._ctx.CreateTexture(new TextureDesc(InternalFormat.R16, AtlasSide, AtlasSide, Use: TextureUse.Sampled | TextureUse.TransferDst,
            Name: "KPAF lamp walls"));
        using (var batch = lamps._ctx.Uploads.Begin()) batch.Write(_atlas, 0, 0, new PixelRect(0, 0, 1, 1), stackalloc byte[2]);
        _empty = LampWalls.EmptyTiles(lamps);
        LampWalls.EmptyTiles(lamps) = _atlas;
    }

    /// <summary>
    /// Whether this is the world's lamps' (a new world makes new ones).
    /// </summary>
    public bool Of(WorldLamps lamps) => ReferenceEquals(_lamps, lamps);

    /// <summary>
    /// Ends the tracer's work. The texture goes with the client's lamps.
    /// </summary>
    public void Stop() => _stop.Cancel();

    /// <summary>
    /// With the client's lamps: also lets go of the client's own empty texture, which they no longer hold.
    /// </summary>
    public void Dispose()
    {
        Stop();
        _empty.Dispose();
    }

    /// <summary>
    /// After the client filled this frame's lamp rows: writes each lamp's picture's place into its row, uploads finished pictures and starts the next
    /// look at the walls.
    /// </summary>
    public void Frame(WorldObjectRenderer? objects)
    {
        _frame++;
        if (_look is { IsFaulted: true }) throw _look.Exception!.GetBaseException();

        Upload();

        bool look = objects is not null && _look is null or { IsCompleted: true } && Environment.TickCount64 - _lastLook >= LookEvery;
        if (look) _views.Clear();
        int firstCarried = _lamps._lamps!.Length;
        for (int k = 0; k < _lamps._near.Count; k++)
        {
            int lamp = _lamps._near[k].Lamp;
            var l = _lamps.Lamp(lamp);
            var tile = lamp >= firstCarried ? Carried(l) : Standing(l);
            tile.Used = _frame;
            if (look) _views.Add(new LampView(tile, l.Position, l.Radius, l.OwnFixture ? l.PlacementId : null));
            if (tile.Slot < 0) continue;

            // z the place, w the side, negative for a picture of every direction (LampShaders.TileVisibility).
            int x = tile.Slot % PerRow * LampTracer.Side / Unit, y = tile.Slot / PerRow * LampTracer.Side / Unit;
            ref var row = ref _lamps._dataValues[k * WorldLamps.DataWidth + 4];
            row.Z = y * UnitsPerRow + x;
            row.W = -LampTracer.Side;
        }
        if (_carried.Count > 0) _carried.RemoveAll(t => t.Used != _frame && Release(t));

        if (look && _views.Count > 0) Look(objects!);
    }

    /// <summary>
    /// The picture of a lamp that stands still.
    /// </summary>
    LampTile Standing(WorldLight l)
    {
        var key = (l.Position, l.Radius, l.Direction);
        if (!_standing.TryGetValue(key, out var tile)) _standing[key] = tile = new LampTile();
        return tile;
    }

    /// <summary>
    /// The picture of a carried lamp: the nearest of the last frame's.
    /// </summary>
    LampTile Carried(WorldLight l)
    {
        LampTile? best = null;
        float nearest = CarriedStep * CarriedStep;
        foreach (var t in _carried)
            if (t.Used != _frame && Vector3.DistanceSquared(t.Position, l.Position) is var d && d < nearest) (best, nearest) = (t, d);

        if (best is null) _carried.Add(best = new LampTile());
        best.Position = l.Position;
        return best;
    }

    /// <summary>
    /// Gives the walls round the camera and the lit lamps to the tracer's thread.
    /// </summary>
    void Look(WorldObjectRenderer objects)
    {
        _lastLook = Environment.TickCount64;
        _tracer ??= new LampTracer(objects._objects.Install);
        _walls.Clear();
        var grid = _lamps.Centre();
        var sites = objects.Construction;
        foreach (var zone in objects._streamer.AllZones)
        {
            if (ObjectStreamer.ZoneDistance(zone.X0, zone.Z0, grid) > WallRange) continue;
            foreach (var inst in CollectionsMarshal.AsSpan(zone.Real))
            {
                // A site under construction is drawn open, so its walls do not count yet.
                if (inst.Placed.Kind != PlacedKind.BuildingPart || !inst.InWorld || sites is { Count: > 0 } && sites.ContainsKey(inst.Placed.PlacementId)) continue;
                _walls.Add(new Wall(inst.Placed, inst.Transform, inst.Centre, inst.Radius));
            }
        }

        var tracer = _tracer;
        var stop = _stop.Token;
        int threads = Math.Clamp(Environment.ProcessorCount / 4, 1, 4);
        _look = Task.Factory.StartNew(() =>
        {
            Thread.CurrentThread.Priority = ThreadPriority.BelowNormal;
            tracer.Run(_walls, _views, threads, stop);
        }, CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default);
    }

    /// <summary>
    /// Uploads a few finished pictures, each to its lamp's place.
    /// </summary>
    void Upload()
    {
        if (_tracer is null || _tracer.Done.IsEmpty) return;

        using var batch = _lamps._ctx.Uploads.Begin();
        for (int n = 0; n < UploadsPerFrame && _tracer.Done.TryDequeue(out var done); n++)
        {
            bool placed = done.Tile.Slot >= 0 || Take(done.Tile);
            done.Tile.Waiting = false;
            if (!placed) continue;

            int x = done.Tile.Slot % PerRow * LampTracer.Side, y = done.Tile.Slot / PerRow * LampTracer.Side;
            batch.Write(_atlas, 0, 0, new PixelRect(x, y, LampTracer.Side, LampTracer.Side), MemoryMarshal.AsBytes(done.Picture.AsSpan()));
        }
    }

    /// <summary>
    /// A place for a picture: a free one, else that of the lamp unused the longest.
    /// </summary>
    bool Take(LampTile tile)
    {
        // Put out since: without a place its picture is made again when it is lit again (LampTracer.Changed).
        if (tile.Used < _frame - 1) return false;

        if (_free.Count == 0)
        {
            var oldest = _standing.MinBy(e => e.Value.Slot < 0 ? long.MaxValue : e.Value.Used);
            if (oldest.Value is null || oldest.Value.Slot < 0 || oldest.Value.Used >= _frame - 1) return false;
            Release(oldest.Value);
            _standing.Remove(oldest.Key);
        }
        tile.Slot = _free.Pop();
        return true;
    }

    /// <summary>
    /// Frees a lamp's place; always true.
    /// </summary>
    bool Release(LampTile tile)
    {
        if (tile.Slot >= 0) _free.Push(tile.Slot);
        tile.Slot = -1;
        return true;
    }
}

/// <summary>
/// Small readings of the client's lamps.
/// </summary>
static class LampReadings
{
    /// <summary>
    /// The middle of the lamps' grid, which follows the camera: from the nearest lamp, as the grid itself is set later in the frame.
    /// </summary>
    public static Vector3 Centre(this WorldLamps lamps) => lamps.RowLamp(0).Position;
}
