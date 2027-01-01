using System.Numerics;
using KenshiPatchesAndFixesMeitou.Lamps;
using Meitou.Data.World;

namespace EngineTests;

/// <summary>
/// The fixes that are code, not record changes (0.3.0): the zone map this mod ships and the lamps' rays.
/// </summary>
static class CodeFixScenarios
{
    public static readonly (string Name, Action<Checks> Run)[] All =
    [
        ("accurate zones: only black pixels of the game's map changed, and the game's reader takes it", Zones),
        ("lamps: a ray stops at the nearest triangle, as a plain search finds it", Rays),
        ("lamps: the client's lighting text takes the lookup, once", LightingText),
    ];

    static void Zones(Checks t)
    {
        byte[] ours = File.ReadAllBytes(Path.Combine(Harness.ModFolder, "zones", "KpafZones.tga"));
        byte[] game = File.ReadAllBytes(Path.Combine(Environment.GetEnvironmentVariable("KENSHI_PATH")!, "data/newland/land/areasmap.tga"));
        var a = Meitou.Data.Textures.TgaReader.Read(game);
        var b = Meitou.Data.Textures.TgaReader.Read(ours);
        int changed = 0, wrong = 0;
        for (int z = 0; z < a.Height; z++)
            for (int x = 0; x < a.Width; x++)
            {
                var (r, g, c, _) = a[x, z];
                var (r2, g2, c2, _) = b[x, z];
                if ((r, g, c) == (r2, g2, c2)) continue;
                changed++;
                if ((r | g | c) != 0) wrong++;
            }
        t.That(a.Width == b.Width && a.Height == b.Height && changed > 500 && wrong == 0, $"{changed} pixels without a zone got one, no zone moved ({wrong})");
        t.That(WeatherAreas.FromTga(ours) is not null, "the game's reader takes the map");
    }

    static void Rays(Checks t)
    {
        var random = new Random(3);
        Vector3 Point(float size) => new(((float)random.NextDouble() - 0.5f) * size, ((float)random.NextDouble() - 0.5f) * size, ((float)random.NextDouble() - 0.5f) * size);
        var corners = new List<Vector3>();
        for (int i = 0; i < 800; i++)
        {
            var at = Point(200);
            corners.AddRange([at, at + Point(40), at + Point(40)]);
        }
        var tree = new MeshTree([.. corners]);
        var single = Enumerable.Range(0, 800).Select(i => new MeshTree([.. corners.Skip(3 * i).Take(3)])).ToList();
        int bad = 0, hits = 0;
        for (int i = 0; i < 2000; i++)
        {
            Vector3 origin = Point(150), direction = Vector3.Normalize(Point(2));
            float plain = single.Min(m => m.Hit(origin, direction, 2, 300)), found = tree.Hit(origin, direction, 2, 300);
            if (plain < 300) hits++;
            if (MathF.Abs(plain - found) > 0.01f) bad++;
        }
        t.That(bad == 0 && hits > 200, $"2,000 rays, {hits} stopped, {bad} differ");
    }

    static void LightingText(Checks t)
    {
        string text = Meitou.Game.Rendering.Sky.AtmosphereShaders.Functions, edited = LampWalls.Edit(text);
        t.That(edited != text && !edited.Contains(") 1.0\n        #else", StringComparison.Ordinal) && edited.Contains("#define LAMP_TILE_CHEAP", StringComparison.Ordinal),
            "the lighting text of this MeitouClient is the one the fix knows");
        t.That(LampWalls.Edit(edited).Count(c => c == '\n') == edited.Count(c => c == '\n'), "edited twice, it is the same");
        t.That(LampWalls.Edit("void main() {}") == "void main() {}", "any other shader is left alone");
    }
}
