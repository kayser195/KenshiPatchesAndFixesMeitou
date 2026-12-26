using Meitou.Data.Fcs;

namespace EngineTests;

/// <summary>
/// The build output carries the mod's Workshop identity (README "Updating the Workshop item from FCS"): FCS updates item 3858034539 only when
/// the uploaded folder's <c>_KenshiPatchesAndFixesMeitou.info</c> names it, and the version the launchers show is the <c>.mod</c> header's.
/// </summary>
static class WorkshopScenarios
{
    const string WorkshopId = "3858034539";
    const string Name = "KenshiPatchesAndFixesMeitou";

    /// <summary>
    /// The lowest header version the build may carry: the version of the last upload that raised it (1 until 2026-12-18, then 2).
    /// </summary>
    const int MinimumVersion = 6;

    /// <summary>
    /// 0.2.0: the description's own limit (bytes), a margin under the 8,192 bytes FCS can read (as MeitouBetterBuilding 1.1.1; the build's
    /// CheckFcsReadable target refuses more too).
    /// </summary>
    const int MaxDescription = 7700;

    /// <summary>
    /// Every length-prefixed string of a .mod header (type 17), walked as FCS's GameData.readHeader walks it: author, description,
    /// dependencies, references, then (inside the stated header length) the merged names and the delete requests. Problem: where the walk fails.
    /// </summary>
    static (List<(string Name, int Bytes)> Strings, string? Problem) FcsHeaderStrings(byte[] d)
    {
        var strings = new List<(string, int)>();
        int p = 0;
        int I32() { if (p + 4 > d.Length) throw new EndOfStreamException(); int v = BitConverter.ToInt32(d, p); p += 4; return v; }
        int U8() { if (p + 1 > d.Length) throw new EndOfStreamException(); return d[p++]; }
        void Str(string name)
        {
            int n = I32();
            if (n <= 0) { strings.Add((name, 0)); return; }
            if (p + n > d.Length) throw new EndOfStreamException();
            strings.Add((name, n));
            p += n;
        }
        try
        {
            if (I32() < 17) return (strings, "not an FCS type 17 file");
            long end = (uint)I32() + (long)p;
            I32();
            Str("author"); Str("description"); Str("dependencies"); Str("references");
            if (p < end)
            {
                I32(); I32(); int merged = U8();
                for (int k = 0; k < merged; k++) { if (I32() > 256) break; p -= 4; Str("merged name"); I32(); I32(); }
            }
            if (p < end)
            {
                int deletes = U8();
                while (deletes-- > 0) { Str("delete-request name"); I32(); Str("delete-request items"); }
            }
            return (strings, p == end ? null : $"the walk ends at byte {p}, the header says {end}");
        }
        catch (EndOfStreamException)
        {
            return (strings, $"the header ends early ({d.Length} bytes)");
        }
    }

    /// <summary>A made-up type 17 header with these strings (no merged names or delete requests) and no records.</summary>
    static byte[] FcsHeaderBytes(string author, string description, string dependencies, string references)
    {
        var body = new MemoryStream();
        var w = new BinaryWriter(body);
        w.Write(14);
        foreach (string s in new[] { author, description, dependencies, references })
        {
            byte[] b = System.Text.Encoding.UTF8.GetBytes(s);
            w.Write(b.Length);
            w.Write(b);
        }
        w.Write(0u); w.Write(0u); w.Write((byte)0); w.Write((byte)0);
        var file = new MemoryStream();
        var f = new BinaryWriter(file);
        f.Write(17);
        f.Write((uint)body.Length);
        f.Write(body.ToArray());
        f.Write(0);
        return file.ToArray();
    }


    public static readonly (string Name, Action<Checks> Run)[] All =
    [
        ("Workshop identity: the build folder holds the item's .info, picture and .mod, at the raised version", Identity),
        ("the .mod header FCS can read: no header string over 7,700 bytes, the 0.2.0 description and credits", Readable),
    ];

    /// <summary>
    /// The .mod (project and output) walks as FCS reads it, every header string at most <see cref="MaxDescription"/> bytes; the walker sees an
    /// over-long string; the description says what 0.2.0 holds and leaves out, with the credits line.
    /// </summary>
    static void Readable(Checks c)
    {
        string output = Harness.ModFolder;
        string project = Path.GetFullPath(Path.Combine(output, "../../.."));
        foreach (string path in new[] { Path.Combine(project, $"{Name}.mod"), Path.Combine(output, $"{Name}.mod") })
        {
            var (strings, problem) = FcsHeaderStrings(File.ReadAllBytes(path));
            c.That(problem is null, $"{path}: the header walks to its stated end", problem ?? "");
            c.That(strings.Count >= 4, $"{path}: author, description, dependencies, references", strings.Count.ToString());
            foreach (var (name, n) in strings) c.That(n <= MaxDescription, $"{path}: {name} {n} bytes, at most {MaxDescription}");
        }
        c.That(FcsHeaderStrings(FcsHeaderBytes("a", new string('x', 7701), "", "")).Strings.Any(s => s.Bytes > MaxDescription),
            "the check sees a 7,701-byte description");
        c.That(FcsHeaderStrings(FcsHeaderBytes("a", "b", new string('y', 9000), "")).Strings.Any(s => s.Name == "dependencies" && s.Bytes == 9000),
            "the dependencies text is checked too");

        string d = FcsReader.ReadFile(Path.Combine(output, $"{Name}.mod")).Description;
        c.That(d.Contains("28 small mods merged whole") && d.Contains("Longer mercenary contracts") && d.Contains("[h2]Credits[/h2]") && d.Contains("CREDITS.md")
            && d.Contains("FrankieWuzHere") && d.Contains("Semmy"), "the description lists the 28, the contracts and the credits line");
        // 0.2.3: Hard labor uses strength is carried for its mine storage only.
        c.That(!d.Contains("29 small mods") && d.Contains("[b]Bigger mine storage[/b]") && d.Contains("id=1450242948") && d.Contains("lucidmadness")
            && d.Contains("uses Labouring again") && d.Contains("MeitouMiningBlend") && !d.Contains("Anti-Assassinate, Hard labor uses strength"),
            "0.2.3: the mine storage line credits lucidmadness and the Workshop item, hand mining uses Labouring, MeitouMiningBlend named");
        c.That(d.Contains("MeitouClient 0.49.1 or later") && !d.Contains("0.33.0"), "it states the minimum MeitouClient 0.49.1");
        c.That(d.Contains("More Mercenary Contract Options, Fixing Clipping Issues and Minor Mesh Fixes are not merged"), "it says what is not merged");
        c.That(!d.Contains("Fix Portrate (characters") && !d.Contains("picture is not included") && !d.Contains("keeps the base game's picture"),
            "the removed claims are gone (character portraits, the Foodcube picture)");
    }

    static void Identity(Checks c)
    {
        string output = Harness.ModFolder;
        string project = Path.GetFullPath(Path.Combine(output, "../../.."));

        string info = Path.Combine(output, $"_{Name}.info");
        c.That(File.Exists(info), "the output holds the .info");
        string text = File.Exists(info) ? File.ReadAllText(info) : "";
        c.That(text.Contains($"<id>{WorkshopId}</id>", StringComparison.Ordinal), $"the .info names Workshop item {WorkshopId}");
        c.That(text.Contains($"<mod>{Name}</mod>", StringComparison.Ordinal), "the .info names the mod by its folder and .mod name");

        string img = Path.Combine(output, $"_{Name}.img");
        c.That(File.Exists(img) && new FileInfo(img).Length is > 0 and < 1024 * 1024, "the output holds the picture, under Steam's 1 MB preview limit");

        string mod = Path.Combine(output, $"{Name}.mod");
        var file = FcsReader.ReadFile(mod);
        c.That(file.FileType == FcsFileType.V17 && file.Records.Count == 0, "the .mod is an FCS type 17 file with no records",
            $"{file.FileType}, {file.Records.Count} records");
        c.That(file.Version >= MinimumVersion, $"the .mod header version is at least {MinimumVersion}", $"{file.Version}");
        c.That(file.Author.Length > 0 && file.Description.Length > 0, "the .mod keeps its author and Workshop description");

        foreach (string name in new[] { $"_{Name}.info", $"_{Name}.img", $"{Name}.mod" })
        {
            string source = Path.Combine(project, name);
            c.That(File.Exists(source) && File.ReadAllBytes(source).AsSpan().SequenceEqual(File.ReadAllBytes(Path.Combine(output, name))),
                $"the output's {name} is the project's");
        }
    }
}
