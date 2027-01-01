using System.Text.Json;
using KenshiPatchesAndFixesMeitou.Model;
using KenshiPatchesAndFixesMeitou.Rules;

namespace KenshiPatchesAndFixesMeitou.Engine;

/// <summary>
/// The mod folder's data: <c>data/*.json</c> (one per source) and <c>conflicts.json</c>. A file that is missing a part, of another format or that
/// does not parse is logged and left out; the rest still load. The race rules follow the sources as a data file of their own
/// (<see cref="RuleSets"/>), built in code. Since 0.2.2 each small mod's sets take that mod's kind from <see cref="Settings.SmallModKinds"/>
/// as they load (four small mods' data files give another kind; the data is not regenerated for it).
/// </summary>
public sealed class DataFiles
{
    /// <summary>
    /// The sources' load order: Crunk's description says it is meant to load after the Unofficial Patches; this mod's own sets ("meitou") last,
    /// as they finish or build on the others' (a meitou set may require a set of them); then the small mods taken in whole (Fixed Farm Storage, Storage
    /// Amount Doubled, Cubic Cubes, Training Dummy (Attack Stat) Tweak), which share no edit with the others; then (0.2.0) the 29 small mods of the
    /// "Small mods" group and the longer mercenary contracts; any other source after these.
    /// </summary>
    public static readonly string[] SourceOrder =
    [
        "upk", "shidan", "crunk", "meitou", "farmstorage", "storagedoubled", "cubiccubes", "trainingdummy",
        // 0.2.0: the small mods taken in whole, in the order they load in a load order holding them (tools/DataGen's SmallMods.All), then this
        // mod's own longer mercenary contracts.
        "generalbalance", "weakenemies", "hivesoldiers", "armorcolors", "crossbowmen", "forgivingtoughness", "tradedisguised", "uniquerecruits",
        "strongergates", "splints", "cheapcopper", "sensibleslavers", "prisonercages", "platejackets", "moreskeletons", "antisneak",
        "antiassassinate", "hardlabor", "funcrossbows", "drinkablewater", "usefulshoes", "shoppingecon", "purchasingpower", "econfood",
        "shopsmoreitems", "pocketchange", "skeletonkits", "letstalk", "profitableslavery", "nobleshoes", "noblesquads", "traderoutes",
        "foodforeveryone", "backpacks", "gorillofur", "longercontracts",
    ];

    /// <summary>
    /// The data files, in source order, then the race rules' (<see cref="RuleSets.Source"/>).
    /// </summary>
    public List<DataFile> Sources { get; } = [];

    /// <summary>
    /// The conflict file, or an empty one when it is missing or unreadable.
    /// </summary>
    public ConflictFile Conflicts { get; set; } = new();

    /// <summary>
    /// Loads the data files of <paramref name="folder"/>.
    /// </summary>
    public static DataFiles Load(string folder, Action<string> log)
    {
        var files = new DataFiles();
        string data = Path.Combine(folder, "data");
        var paths = Directory.Exists(data) ? Directory.GetFiles(data, "*.json").Order(StringComparer.Ordinal) : Enumerable.Empty<string>();
        foreach (string path in paths)
        {
            if (Read<DataFile>(path, log) is { } file && Valid(file, path, log)) files.Sources.Add(file);
        }

        files.Sources.RemoveAll(f => f.Source == RuleSets.Source);
        files.Sources.Sort((a, b) => Rank(a.Source).CompareTo(Rank(b.Source)));
        Settings.SmallModKinds.Apply(files.Sources);
        files.Sources.Add(RuleSets.File(files.Sources));
        files.Conflicts = Read<ConflictFile>(Path.Combine(folder, "conflicts.json"), log) ?? new ConflictFile();
        return files;
    }

    /// <summary>
    /// Whether change set id <paramref name="id"/> names a set of a source that loads before <paramref name="source"/>.
    /// </summary>
    static bool Earlier(string id, string source) =>
        id.IndexOf('/') is int slash and > 0 && Rank(id[..slash]) < Rank(source) && Array.IndexOf(SourceOrder, id[..slash]) >= 0;

    /// <summary>
    /// A source's place in <see cref="SourceOrder"/>; any other after them.
    /// </summary>
    static int Rank(string source) => Array.IndexOf(SourceOrder, source) is int i and >= 0 ? i : SourceOrder.Length;

    /// <summary>
    /// One JSON file, or null when it is missing, does not parse or is of another format (logged).
    /// </summary>
    static T? Read<T>(string path, Action<string> log) where T : class
    {
        if (!File.Exists(path))
        {
            log($"{Path.GetFileName(path)} is missing.");
            return null;
        }

        try
        {
            var value = JsonSerializer.Deserialize<T>(File.ReadAllText(path), Formats.Json);
            int format = value switch { DataFile d => d.Format, ConflictFile c => c.Format, _ => Formats.Current };
            if (format == Formats.Current) return value;

            log($"{Path.GetFileName(path)} has format {format}, this build reads {Formats.Current}: left out.");
        }
        catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException)
        {
            log($"could not read {Path.GetFileName(path)} ({e.Message}): left out.");
        }
        return null;
    }

    /// <summary>
    /// Whether a data file names its source and every change set and edit has an id, the ids being unique, and each set it requires comes earlier in
    /// the file or belongs to a source loaded before it (its id starts with that source's key; logged when not). A required set of another file that
    /// is missing at run time makes the set skip (<see cref="Outcome.NeedsSet"/>).
    /// </summary>
    static bool Valid(DataFile file, string path, Action<string> log)
    {
        var ids = new HashSet<string>(StringComparer.Ordinal);
        string? problem = file.Source.Length == 0 ? "no source" : null;
        foreach (var set in file.ChangeSets)
        {
            if (problem is not null) break;

            if (set.Id.Length == 0 || !ids.Add(set.Id)) problem = $"change set id '{set.Id}' is empty or repeated";
            else if (set.Edits.Any(e => e.Id.Length == 0 || e.Record.Length == 0)) problem = $"change set {set.Id} has an edit without an id or record";
            else if (set.Requires?.FirstOrDefault(r => r == set.Id || !(ids.Contains(r) || Earlier(r, file.Source))) is { } missing)
                problem = $"change set {set.Id} requires '{missing}', which is not an earlier set of the file or of a source loaded before it";
        }

        if (problem is null) return true;

        log($"{Path.GetFileName(path)}: {problem}: left out.");
        return false;
    }
}
