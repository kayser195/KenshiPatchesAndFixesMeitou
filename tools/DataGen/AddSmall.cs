using System.Text.Json;
using KenshiPatchesAndFixesMeitou.Model;
using Meitou.Data;
using Meitou.Data.Fcs;

namespace DataGen;

/// <summary>
/// <c>--add</c>: takes in the small mods that have no data file yet and leaves every other data file as it is, for when the compilations' own files
/// are no longer on this computer (a full run reads them). Writes the new <c>data/&lt;key&gt;.json</c> files, and adds the conflicts and identical
/// changes the new mods are in to <c>conflicts.json</c>; every decision of <see cref="SmallMods.InternalRules"/> is checked on the whole file.
/// </summary>
static class AddSmall
{
    /// <summary>
    /// Runs it: reads and checks everything first, then writes.
    /// </summary>
    public static void Run(Options options, GameDatabase db, IReadOnlyDictionary<string, string> mods, IReadOnlyDictionary<string, DataFile> previous,
        Func<string, string> hash)
    {
        // This mod's own fur picture and the set that uses it: made anew each time, they need no other mod.
        GorilloFur.Write(options.Game, options.Out);
        CoastZones.Write(options.Game, options.Out);
        File.WriteAllText(Path.Combine(options.Out, "data", GorilloFur.Key + ".json"), JsonSerializer.Serialize(GorilloFur.Data(), Formats.Json) + "\n");

        var added = SmallMods.ReadAll(mods, previous, db).Where(r => !previous.ContainsKey(r.Mod.Key)).ToList();
        if (added.Count == 0)
        {
            Console.WriteLine("--add: every small mod already has its data file");
            return;
        }

        List<Statement>? Other(string file) =>
            mods.TryGetValue(Path.GetFileNameWithoutExtension(file), out string? path) ? Statements.Read(file, FcsReader.ReadFile(path), db) : null;

        var compared = previous.Values
            .Select(f => (f.Source, Statements: f.ChangeSets.SelectMany(c => c.Edits).Select(e => new Statement(f.Source, e, true)).ToList())).ToList();
        var files = new List<DataFile>();
        foreach (var r in added)
        {
            var notes = new List<string>();
            var file = SmallMods.Build(r, db, options.Game, Other, hash, out _, out var dropped, notes);
            if (dropped.Count > 0) throw new InvalidOperationException($"{r.Mod.Key}: {dropped.Count} sets name files of its own folder: use a full run");

            files.Add(file);
            compared.Add((r.Mod.Key, r.Statements.Where(s => s.Changes).ToList()));
            Console.WriteLine($"data/{r.Mod.Key}.json: {file.ChangeSets.Count} change sets, {file.ChangeSets.Sum(c => c.Edits.Count)} edits");
            foreach (string note in notes) Console.WriteLine("  note: " + note);
        }

        string conflictsPath = Path.Combine(options.Out, "conflicts.json");
        var conflicts = JsonSerializer.Deserialize<ConflictFile>(File.ReadAllText(conflictsPath), Formats.Json)!;
        var keys = added.Select(r => r.Mod.Key).ToHashSet(StringComparer.Ordinal);
        var found = Conflicts.Find(compared, conflicts);
        foreach (var c in found.Conflicts.Where(c => c.Versions.Any(v => keys.Contains(v.Source))))
        {
            if (conflicts.Conflicts.Any(x => x.Key == c.Key))
                throw new InvalidOperationException($"{c.Key} ({c.RecordName}) is already a conflict of other sources: decide it by hand");

            conflicts.Conflicts.Add(c);
            Console.WriteLine($"  NEW conflict {c.Key} ({c.RecordName}): {string.Join(" vs ", c.Versions.Select(v => $"{v.Source} {v.Value}"))}");
        }
        foreach (var same in found.Identical.Where(i => i.Sources.Any(keys.Contains)))
        {
            conflicts.Identical.RemoveAll(i => i.Key == same.Key);
            conflicts.Identical.Add(same);
        }
        conflicts.Conflicts = [.. conflicts.Conflicts.OrderBy(c => c.Key, StringComparer.Ordinal)];
        conflicts.Identical = [.. conflicts.Identical.OrderBy(c => c.Key, StringComparer.Ordinal)];
        SmallMods.Decide(conflicts);

        foreach (var file in files)
            File.WriteAllText(Path.Combine(options.Out, "data", file.Source + ".json"), JsonSerializer.Serialize(file, Formats.Json) + "\n");
        File.WriteAllText(conflictsPath, JsonSerializer.Serialize(conflicts, Formats.Json) + "\n");
    }
}
