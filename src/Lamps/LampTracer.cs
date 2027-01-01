using System.Collections.Concurrent;
using System.Numerics;
using System.Runtime.ExceptionServices;
using Meitou.Content;
using Meitou.Data;
using Meitou.Data.World;

namespace KenshiPatchesAndFixesMeitou.Lamps;

/// <summary>
/// A part that can stand in a lamp's way, as the renderer has it now.
/// </summary>
readonly record struct Wall(PlacedMesh Placed, Matrix4x4 Transform, Vector3 Centre, float Radius);

/// <summary>
/// A lamp to look out from: where it is, how far it reaches, and the placement of its own fixture (null: none), which never shades it.
/// </summary>
readonly record struct LampView(LampTile Tile, Vector3 Position, float Reach, string? OwnFixture);

/// <summary>
/// Works out, off the render thread and on the processor only, how far each lamp's light gets in every direction before a building's wall, floor,
/// roof or door stops it: a square picture of distances, one per lamp (<see cref="Side"/> texels a side, the directions laid out as the game's own lamp tiles
/// are, docs/render-lights.md). A lamp is looked at again only when something in its reach changed (a door, a new wall).
/// </summary>
sealed class LampTracer(GameInstall install)
{
    /// <summary>
    /// Texels per side of a lamp's picture.
    /// </summary>
    public const int Side = 128;

    /// <summary>
    /// How near the lamp nothing counts (its own glass and bracket), and the distance used instead for a lamp that sits inside something.
    /// </summary>
    const float Near = 2, NearInside = 15;

    /// <summary>
    /// The smallest part that counts, by its bounds' radius: nails, signs and handles cast no light shadow.
    /// </summary>
    const float SmallestPart = 12;

    static readonly Vector3[] Directions = MakeDirections();

    readonly ConcurrentDictionary<string, Lazy<MeshTree>> _meshes = new(StringComparer.OrdinalIgnoreCase);
    readonly ConcurrentDictionary<GameRecord, bool> _furniture = new(ReferenceEqualityComparer.Instance);

    /// <summary>
    /// The finished pictures, for the render thread to upload.
    /// </summary>
    public ConcurrentQueue<(LampTile Tile, ushort[] Picture)> Done { get; } = new();

    /// <summary>
    /// A part ready for the rays: the way into its mesh's own space and a number that changes when it moves.
    /// </summary>
    readonly record struct Blocker(string Mesh, string Placement, Matrix4x4 ToMesh, Vector3 Centre, float Radius, long Mark);

    /// <summary>
    /// Looks out from every lamp whose surroundings changed since its last picture, in the order given, on <paramref name="threads"/> threads (this
    /// one and helpers that end with the call).
    /// </summary>
    public void Run(List<Wall> walls, List<LampView> lamps, int threads, CancellationToken stop)
    {
        var blockers = new List<Blocker>(walls.Count);
        foreach (var wall in walls)
            if (Blocks(wall) && Matrix4x4.Invert(wall.Transform, out var toMesh))
                blockers.Add(new Blocker(wall.Placed.MeshPath, wall.Placed.PlacementId, toMesh, wall.Centre, wall.Radius, MarkOf(wall)));

        // Most looks find nothing changed, so that is settled here and helpers start only for real work.
        var work = new List<(LampView Lamp, List<Blocker> Near, long Mark)>();
        foreach (var lamp in lamps)
            if (Changed(lamp, blockers) is var (near, mark) && near is not null) work.Add((lamp, near, mark));

        int next = -1;
        Exception? failed = null;
        void Work()
        {
            try
            {
                while (!stop.IsCancellationRequested && Interlocked.Increment(ref next) is var i && i < work.Count) Look(work[i].Lamp, work[i].Near, work[i].Mark);
            }
            catch (Exception e)
            {
                Interlocked.CompareExchange(ref failed, e, null);
            }
        }

        var helpers = new List<Thread>();
        for (int t = 1; t < Math.Min(threads, work.Count); t++)
        {
            var helper = new Thread(Work) { IsBackground = true, Priority = ThreadPriority.BelowNormal, Name = "KPAF lamps" };
            helper.Start();
            helpers.Add(helper);
        }
        Work();
        foreach (var helper in helpers) helper.Join();
        if (failed is not null) ExceptionDispatchInfo.Throw(failed);
    }

    /// <summary>
    /// Whether a part stops light: a building's own (walls, floors, roofs, doors), not furniture and not what stands inside by a layout.
    /// </summary>
    bool Blocks(in Wall wall) => wall.Radius >= SmallestPart && wall.Placed.Kind == PlacedKind.BuildingPart && wall.Placed.ParentPlacementId is null
        && !_furniture.GetOrAdd(wall.Placed.Owner, r => r.GetBool("is interior furniture") || r.GetBool("is exterior furniture"));

    /// <summary>
    /// A number of the part's mesh and place, to a twentieth of a unit.
    /// </summary>
    static long MarkOf(in Wall wall)
    {
        var m = wall.Transform;
        var at = m.Translation;
        var hash = new HashCode();
        hash.Add(wall.Placed.MeshPath, StringComparer.OrdinalIgnoreCase);
        foreach (float v in (ReadOnlySpan<float>)[at.X * 20, at.Y * 20, at.Z * 20, m.M11 * 500, m.M13 * 500, m.M22 * 500, m.M31 * 500, m.M33 * 500])
            hash.Add((int)MathF.Round(v));
        return (long)hash.ToHashCode() * 0x5851F42D4C957F2DL + 0x14057B7EF767814FL;
    }

    /// <summary>
    /// What stands in a lamp's reach and its number, when that is not what its last picture was made of (null: it is).
    /// </summary>
    static (List<Blocker>? Near, long Mark) Changed(in LampView lamp, List<Blocker> blockers)
    {
        var near = new List<Blocker>();
        long mark = HashCode.Combine((int)MathF.Round(lamp.Position.X), (int)MathF.Round(lamp.Position.Y), (int)MathF.Round(lamp.Position.Z), lamp.Reach) | 1;
        foreach (var b in blockers)
        {
            float reach = lamp.Reach + b.Radius;
            if (Vector3.DistanceSquared(b.Centre, lamp.Position) >= reach * reach || b.Placement == lamp.OwnFixture) continue;
            near.Add(b);
            mark += b.Mark;
        }
        return mark == lamp.Tile.Mark && (lamp.Tile.Waiting || lamp.Tile.Slot >= 0) ? (null, mark) : (near, mark);
    }

    /// <summary>
    /// One lamp's new picture.
    /// </summary>
    void Look(in LampView lamp, List<Blocker> near, long mark)
    {
        var at = lamp.Position;
        near.Sort((a, b) => (Vector3.Distance(a.Centre, at) - a.Radius).CompareTo(Vector3.Distance(b.Centre, at) - b.Radius));
        var parts = new (MeshTree Tree, Matrix4x4 ToMesh, Vector3 Origin, Vector3 Offset, float Radius2)[near.Count];
        for (int i = 0; i < parts.Length; i++)
        {
            var b = near[i];
            var offset = b.Centre - at;
            parts[i] = (Tree(b.Mesh), b.ToMesh, Vector3.Transform(at, b.ToMesh), offset, b.Radius * b.Radius);
        }

        var picture = new ushort[Side * Side];
        if (Trace(parts, lamp.Reach, Near, picture) > picture.Length * 6 / 10 && lamp.Reach > 2 * NearInside) Trace(parts, lamp.Reach, NearInside, picture);
        lamp.Tile.Mark = mark;
        lamp.Tile.Waiting = true;
        Done.Enqueue((lamp.Tile, picture));
    }

    /// <summary>
    /// Fills <paramref name="picture"/> with the distances, 65535 the lamp's reach; returns how many rays met something within 8 units.
    /// </summary>
    static int Trace((MeshTree Tree, Matrix4x4 ToMesh, Vector3 Origin, Vector3 Offset, float Radius2)[] parts, float reach, float from, ushort[] picture)
    {
        int close = 0;
        for (int r = 0; r < picture.Length; r++)
        {
            var d = Directions[r];
            float hit = reach;
            foreach (ref readonly var p in parts.AsSpan())
            {
                // The part's bounds: missed, or farther than what the ray met already.
                float along = Vector3.Dot(p.Offset, d), half = p.Radius2 - (p.Offset.LengthSquared() - along * along);
                if (half < 0) continue;
                half = MathF.Sqrt(half);
                if (along + half < 0 || along - half > hit) continue;

                hit = p.Tree.Hit(p.Origin, Vector3.TransformNormal(d, p.ToMesh), from, hit);
            }
            if (hit < 8 && hit < reach) close++;
            picture[r] = (ushort)MathF.Round(MathF.Min(hit / reach, 1) * 65535);
        }
        return close;
    }

    /// <summary>
    /// The box tree of a part's mesh, made when first needed.
    /// </summary>
    MeshTree Tree(string mesh) => _meshes.GetOrAdd(mesh, path => new(() => new MeshTree(new InteriorCollisions(install).RenderTriangles(path)))).Value;

    /// <summary>
    /// The direction of each texel's centre: the game's <c>lampOctDir</c>.
    /// </summary>
    static Vector3[] MakeDirections()
    {
        var directions = new Vector3[Side * Side];
        for (int y = 0; y < Side; y++)
            for (int x = 0; x < Side; x++)
            {
                float px = (x + 0.5f) / Side * 2 - 1, pz = (y + 0.5f) / Side * 2 - 1, up = 1 - MathF.Abs(px) - MathF.Abs(pz);
                if (up < 0) (px, pz) = ((1 - MathF.Abs(pz)) * (px >= 0 ? 1 : -1), (1 - MathF.Abs(px)) * (pz >= 0 ? 1 : -1));
                directions[y * Side + x] = Vector3.Normalize(new Vector3(px, up, pz));
            }
        return directions;
    }
}
