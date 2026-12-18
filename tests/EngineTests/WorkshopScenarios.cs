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
    const int MinimumVersion = 2;

    public static readonly (string Name, Action<Checks> Run)[] All =
    [
        ("Workshop identity: the build folder holds the item's .info, picture and .mod, at the raised version", Identity),
    ];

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
