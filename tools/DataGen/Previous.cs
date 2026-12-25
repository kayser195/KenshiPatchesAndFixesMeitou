using System.Text.Json;
using KenshiPatchesAndFixesMeitou.Model;

namespace DataGen;

/// <summary>
/// The data files as they stood before this run (<c>data/*.json</c> of the mod folder), for the parts a mod no longer installed made: the sets
/// taken from GuardsGiveAShit.mod (and, until 0.2.0, Fix Portrate.mod), the small mods taken in whole (<see cref="SmallMods"/>), and the marks and splits of a standalone mod (<see cref="Standalone"/>). Those mods'
/// changes are fixed once made, so a mod removed after it was taken in (it is on the removable list) keeps its sets as they were generated,
/// rather than stopping generation. Each use is printed.
/// </summary>
static class Previous
{
    /// <summary>
    /// The data files of <paramref name="outDir"/> by source (none when there are none).
    /// </summary>
    public static Dictionary<string, DataFile> Load(string outDir)
    {
        string data = Path.Combine(outDir, "data");
        var files = new Dictionary<string, DataFile>(StringComparer.Ordinal);
        if (!Directory.Exists(data)) return files;

        foreach (string path in Directory.GetFiles(data, "*.json"))
        {
            var file = JsonSerializer.Deserialize<DataFile>(File.ReadAllText(path), Formats.Json)!;
            files[file.Source] = file;
        }
        return files;
    }

    /// <summary>
    /// The section of the earlier markdown report <paramref name="file"/> that starts at the line <paramref name="heading"/>, up to the next
    /// section of the same level or the end, for a mod no longer installed. Throws when the report or the section is missing.
    /// </summary>
    public static string Section(string file, string heading)
    {
        if (!File.Exists(file)) throw new InvalidOperationException($"{file} is missing: cannot carry its section {heading}");

        string text = File.ReadAllText(file).Replace("\r\n", "\n");
        int start = text.StartsWith(heading + "\n", StringComparison.Ordinal) ? 0 : text.IndexOf("\n" + heading + "\n", StringComparison.Ordinal) + 1;
        if (start <= 0 && !text.StartsWith(heading + "\n", StringComparison.Ordinal))
            throw new InvalidOperationException($"{file} has no section {heading} to carry");

        int end = text.IndexOf("\n## ", start + heading.Length, StringComparison.Ordinal);
        string section = end < 0 ? text[start..] : text[start..(end + 1)];
        Console.WriteLine($"  {heading[3..]}: its section of {Path.GetFileName(file)} carried from the earlier report");
        return section;
    }

    /// <summary>
    /// Deep copies of <paramref name="previous"/>' sets of source <paramref name="source"/> that <paramref name="which"/> picks, without their
    /// marks for <paramref name="unmark"/> (put back by <see cref="Replay"/>, so a set is not marked twice). Throws when there are none.
    /// </summary>
    public static List<ChangeSet> Sets(Dictionary<string, DataFile> previous, string source, Func<ChangeSet, bool> which, string why,
        IReadOnlyCollection<string> unmark)
    {
        if (!previous.TryGetValue(source, out var file)) throw new InvalidOperationException($"{why}, and there is no earlier data/{source}.json");

        var sets = file.ChangeSets.Where(which).Select(Copy).ToList();
        if (sets.Count == 0) throw new InvalidOperationException($"{why}, and the earlier data/{source}.json holds none of its sets");

        foreach (var set in sets)
        {
            set.ProvidedBy?.RemoveAll(m => unmark.Contains(m, StringComparer.OrdinalIgnoreCase));
            if (set.ProvidedBy is { Count: 0 }) set.ProvidedBy = null;
        }
        Console.WriteLine($"  {why}: {sets.Count} sets ({sets.Sum(s => s.Edits.Count)} edits) carried from the earlier data/{source}.json");
        return sets;
    }

    /// <summary>
    /// Puts back what <see cref="Standalone"/> did for <paramref name="mod"/> (not installed now) in <paramref name="previous"/>: a set the earlier
    /// data marked whole is marked again; a set split off for it (its id the parent's plus the mod's slug) is split again from its parent, the
    /// same edits moved, with the earlier description. Returns the note.
    /// </summary>
    public static string Replay(List<DataFile> files, Dictionary<string, DataFile> previous, string mod)
    {
        string file = mod + ".mod";
        string suffix = "/" + ChangeSets.Slug(mod);
        int whole = 0, split = 0;
        foreach (var data in files)
        {
            if (!previous.TryGetValue(data.Source, out var before)) continue;

            foreach (var old in before.ChangeSets.Where(s => s.ProvidedBy?.Contains(file, StringComparer.OrdinalIgnoreCase) == true))
            {
                int at = data.ChangeSets.FindIndex(s => s.Id == old.Id);
                if (at >= 0)
                {
                    var set = data.ChangeSets[at];
                    if (set.ProvidedBy?.Contains(file, StringComparer.OrdinalIgnoreCase) != true) (set.ProvidedBy ??= []).Add(file);
                    whole++;
                    continue;
                }

                if (!old.Id.EndsWith(suffix, StringComparison.Ordinal))
                    throw new InvalidOperationException($"{old.Id}: marked as provided by {mod} in the earlier data, but this run makes no such set");

                string parentId = old.Id[..^suffix.Length];
                int p = data.ChangeSets.FindIndex(s => s.Id == parentId);
                if (p < 0) throw new InvalidOperationException($"{old.Id}: its parent set {parentId} is not made by this run");

                var parent = data.ChangeSets[p];
                var keys = old.Edits.Select(EditKeys.Of).ToHashSet(StringComparer.Ordinal);
                var moved = parent.Edits.Where(e => keys.Contains(EditKeys.Of(e))).ToList();
                if (moved.Count != keys.Count) throw new InvalidOperationException($"{old.Id}: its parent {parentId} no longer holds all of its edits");

                parent.Edits = [.. parent.Edits.Except(moved)];
                var copy = Copy(old);
                copy.Edits = moved;
                data.ChangeSets.Insert(p + 1, copy);
                split++;
            }
        }
        return $"standalone mod {mod} is not installed: its marks carried from the earlier data ({whole} sets marked, {split} split)";
    }

    /// <summary>
    /// A deep copy of <paramref name="set"/>.
    /// </summary>
    static ChangeSet Copy(ChangeSet set) =>
        JsonSerializer.Deserialize<ChangeSet>(JsonSerializer.Serialize(set, Formats.Json), Formats.Json)!;
}
