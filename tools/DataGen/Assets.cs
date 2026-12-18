using KenshiPatchesAndFixesMeitou.Model;
using Meitou.Data;

namespace DataGen;

/// <summary>
/// One file a source's edit points a record field at, and where the file was found.
/// </summary>
sealed record AssetUse(Edit Edit, string Field, string File, string Where)
{
    /// <summary>
    /// Whether the file is missing from the game: only in the source's folder, or nowhere.
    /// </summary>
    public bool Missing => Where != Assets.InGame;
}

/// <summary>
/// Checks the filenames sources point record fields at. A code mod ships no files, so an edit whose file is not in the game (its install's
/// folders, or a value the base game's records already use) is left out, with every change set that depends on it.
/// </summary>
static class Assets
{
    /// <summary>
    /// Where a file the game has was found.
    /// </summary>
    public const string InGame = "in the game";

    /// <summary>
    /// Where a file only the source's folder holds was found.
    /// </summary>
    public const string OnlyInMod = "only in the source mod's folder";

    /// <summary>
    /// Where a file found nowhere is.
    /// </summary>
    public const string Nowhere = "not found anywhere";

    /// <summary>
    /// Every filename field <paramref name="edits"/> set (fields, and the fields of added records), with where the file is. Empty values clear a
    /// field and name no file.
    /// </summary>
    public static List<AssetUse> Check(IEnumerable<Edit> edits, string gameFolder, string sourceFolder, GameDatabase db, string? modName = null)
    {
        var baseValues = db.Records
            .SelectMany(r => r.Value.Filenames.Values)
            .Select(Normal)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var result = new List<AssetUse>();
        foreach (var e in edits)
        {
            foreach (var (field, file) in Files(e))
            {
                if (file.Trim().Length == 0) continue;

                result.Add(new AssetUse(e, field, file, Where(file, gameFolder, sourceFolder, baseValues, modName ?? Path.GetFileName(sourceFolder))));
            }
        }
        return result;
    }

    /// <summary>
    /// The filename fields an edit sets.
    /// </summary>
    static IEnumerable<(string Field, string File)> Files(Edit e)
    {
        if (e.Op == EditOps.Field && e.FieldType == FieldTypes.Filename && e.New.Value is { } v) yield return (e.Field!, v.GetString() ?? "");
        if (e.Content is null) yield break;

        foreach (var f in e.Content.Fields.Where(f => f.FieldType == FieldTypes.Filename)) yield return (f.Field, f.Value.GetString() ?? "");
    }

    /// <summary>
    /// Where <paramref name="file"/> is: a path under <c>mods/&lt;folder&gt;/</c> names a mod's folder, any other one the game's folder.
    /// </summary>
    static string Where(string file, string gameFolder, string sourceFolder, HashSet<string> baseValues, string modName)
    {
        string path = Normal(file);
        if (path.StartsWith("mods/", StringComparison.OrdinalIgnoreCase))
        {
            string[] parts = path.Split('/', 3);
            if (parts.Length == 3 && modName.Equals(parts[1], StringComparison.OrdinalIgnoreCase)
                && Find(sourceFolder, parts[2]) is not null) return OnlyInMod;

            return Find(gameFolder, path) is not null ? InGame : Nowhere;
        }

        if (baseValues.Contains(path) || Find(gameFolder, path) is not null) return InGame;
        return Find(sourceFolder, path) is not null ? OnlyInMod : Nowhere;
    }

    /// <summary>
    /// A path with forward slashes and no leading <c>./</c>.
    /// </summary>
    static string Normal(string path)
    {
        string p = path.Replace('\\', '/').Trim();
        while (p.StartsWith("./", StringComparison.Ordinal)) p = p[2..];
        return p.TrimStart('/');
    }

    /// <summary>
    /// The file at <paramref name="relative"/> under <paramref name="root"/>, matching names without regard to case (the game runs on Windows),
    /// or null.
    /// </summary>
    static string? Find(string root, string relative)
    {
        string current = root;
        foreach (string part in relative.Split('/', StringSplitOptions.RemoveEmptyEntries))
        {
            if (part == ".") continue;
            if (!Directory.Exists(current)) return null;

            string? match = Directory.EnumerateFileSystemEntries(current)
                .FirstOrDefault(p => Path.GetFileName(p).Equals(part, StringComparison.OrdinalIgnoreCase));
            if (match is null) return null;

            current = match;
        }
        return File.Exists(current) ? current : null;
    }
}
