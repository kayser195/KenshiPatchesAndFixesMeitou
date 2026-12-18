using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using DataGen;
using KenshiPatchesAndFixesMeitou.Model;
using Meitou.Content;
using Meitou.Data;
using Meitou.Data.Fcs;

namespace DataLint;

/// <summary>
/// The integration report (<c>reports/integration.md</c>): for every mod the install holds (its <c>mods.cfg</c> and every mod folder, the
/// workshop's included), how much of its record changes this mod's data carries (<see cref="Coverage"/>), and what else the mod ships that a
/// data phase cannot carry. A mod is removable only when every change is carried and it ships nothing else; a mod whose additions the data
/// makes under other ids is a duplicate (both apply while it is enabled, unless the sets defer to it).
/// </summary>
static partial class Integration
{
    /// <summary>
    /// The three source mods (they are what the data is made from) and the code mods that hold no records.
    /// </summary>
    static readonly string[] Skip = ["Unofficial Patches for Kenshi", "Shidan's Tweaks & Fixes", "CrunkTweakCompilation"];

    /// <summary>
    /// Files a mod folder holds besides its records that the game does not read as content.
    /// </summary>
    static bool Packaging(string relative)
    {
        string name = Path.GetFileName(relative).ToLowerInvariant();
        return !relative.Contains('/') && (name.EndsWith(".mod") || name.EndsWith(".info") || name.EndsWith(".img") || name.EndsWith(".png")
            || name.EndsWith(".jpg") || name.EndsWith(".txt") || name.EndsWith(".md"));
    }

    /// <summary>
    /// Writes the report for <paramref name="install"/> against the mod folder's data.
    /// </summary>
    public static string Markdown(GameInstall install, GameDatabase db, string modFolder)
    {
        var files = Directory.GetFiles(Path.Combine(modFolder, "data"), "*.json").Order(StringComparer.Ordinal)
            .Select(p => JsonSerializer.Deserialize<DataFile>(File.ReadAllText(p), Formats.Json)!).ToList();
        var conflicts = JsonSerializer.Deserialize<ConflictFile>(File.ReadAllText(Path.Combine(modFolder, "conflicts.json")), Formats.Json);
        var coverage = new Coverage(files, conflicts, db);

        var available = LoadOrder.FindMods(install);
        string cfg = Path.Combine(install.Root, "data", "mods.cfg");
        var enabled = File.Exists(cfg) ? LoadOrder.ParseModsCfg(File.ReadAllLines(cfg)).ToList() : [];
        var rows = new List<Row>();
        foreach (var (name, path) in available.OrderBy(m => m.Key, StringComparer.OrdinalIgnoreCase))
        {
            if (Skip.Contains(name)) continue;

            FcsFile file;
            try { file = FcsReader.ReadFile(path); }
            catch (Exception e) when (e is IOException or InvalidDataException or EndOfStreamException) { continue; }

            var statements = Statements.Read(name, file, db);
            var cov = coverage.Of(name + ".mod", statements);
            var other = OtherContent(path);
            var made = Coverage.Made(cov, out var copied);
            var provided = files.SelectMany(f => f.ChangeSets)
                .Where(c => c.Edits.Count > 0 && c.Edits.All(e => made.Contains(EditKeys.Of(e))) && c.Edits.Any(e => copied.Contains(EditKeys.Of(e))))
                .ToList();
            rows.Add(new Row(name, path, enabled.Contains(name), cov, other, provided, Types(statements, coverage)) { Inherited = Inherited(cov, coverage) });
        }

        var origins = Origins(files);
        string changelog = Path.Combine(Path.GetDirectoryName(modFolder)!, "Unofficial Patches for Kenshi", "Changelog.txt");
        var titles = File.Exists(changelog) ? Titles(changelog) : [];
        return Write(rows, origins, available, enabled, files, titles);
    }

    /// <summary>
    /// The content a mod's folder holds besides its records (folders such as leveldata or meshes, and files the game or a code mod reads), grouped by
    /// top folder.
    /// </summary>
    static List<string> OtherContent(string modPath)
    {
        string folder = Path.GetDirectoryName(modPath)!;
        var groups = new SortedDictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        foreach (string f in Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories))
        {
            string rel = Path.GetRelativePath(folder, f).Replace('\\', '/');
            if (Packaging(rel)) continue;

            string top = rel.Contains('/') ? rel[..rel.IndexOf('/')] + "/" : rel;
            groups[top] = groups.GetValueOrDefault(top) + 1;
        }
        return [.. groups.Select(g => g.Key.EndsWith('/') ? $"{g.Key} ({g.Value} files)" : g.Key)];
    }

    /// <summary>
    /// The mod's reference entries (its own records mapped to the data's) that a record would also get through an <c>inherits from</c> entry the
    /// data gives it: the inherited record, one the data adds, holds the same entry. Each as text for the report.
    /// </summary>
    static List<string> Inherited(ModCoverage cov, Coverage data)
    {
        var result = new List<string>();
        foreach (var s in cov.Missing.Where(s => s.Edit.Op == EditOps.Reference && s.Edit.New.Values is not null))
        {
            string target = cov.Map.GetValueOrDefault(s.Edit.Target!, s.Edit.Target!);
            foreach (var parent in data.ByKey.Where(k => k.Key.StartsWith(s.Edit.Record + "|ref|inherits from|", StringComparison.Ordinal))
                .SelectMany(k => k.Value).Where(v => v.Edit.New.Values is not null))
            {
                if (!data.Added.TryGetValue(parent.Edit.Target!, out var add)) continue;
                if (add.Edit.Content?.References.Any(r => r.List == s.Edit.List && r.Target == target) != true) continue;

                result.Add($"{s.Edit.RecordType} '{s.Edit.RecordName.Trim()}' `{s.Edit.List}`: its `{s.Edit.Target}` (= `{target}`), and the same entry inherited "
                    + $"from '{add.Edit.RecordName.Trim()}' (`{add.Edit.Record}`, `{parent.Set.Id}`{(parent.Set.ProvidedBy is { } p ? $", left out while {string.Join(" or ", p)} is loaded" : "")})");
            }
        }
        return result;
    }

    /// <summary>
    /// The type and name of each record the mod adds and each record the data adds, by id (for the report's text).
    /// </summary>
    static Dictionary<string, string> Types(List<Statement> statements, Coverage coverage)
    {
        var names = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var s in statements.Where(s => s.Edit.Op == EditOps.AddRecord)) names[s.Edit.Record] = $"{s.Edit.RecordType} '{s.Edit.RecordName.Trim()}'";
        foreach (var (id, add) in coverage.Added) names.TryAdd(id, $"{add.Edit.RecordType} '{add.Edit.RecordName.Trim()}'");
        return names;
    }

    /// <summary>
    /// The mods the sources bundled, read from the record ids of the data (<c>&lt;n&gt;-&lt;file&gt;.mod</c>, the file that first made the record),
    /// with the number of records by source.
    /// </summary>
    static SortedDictionary<string, SortedDictionary<string, int>> Origins(List<DataFile> files)
    {
        var result = new SortedDictionary<string, SortedDictionary<string, int>>(StringComparer.OrdinalIgnoreCase);
        foreach (var file in files)
        {
            foreach (var edit in file.ChangeSets.SelectMany(c => c.Edits).Where(e => e.Op == EditOps.AddRecord))
            {
                var m = IdFile().Match(edit.Record);
                if (!m.Success) continue;

                string origin = m.Groups[1].Value;
                if (LoadOrder.BaseFiles.Contains(origin) || origin == file.SourceFile) continue;

                if (!result.TryGetValue(origin, out var by)) result[origin] = by = new(StringComparer.Ordinal);
                by[file.Source] = by.GetValueOrDefault(file.Source) + 1;
            }
        }
        return result;
    }

    /// <summary>
    /// The mods the Unofficial Patches' changelog names (its <c>Title:</c> lines), in order, each once, with whether it sits under a
    /// "Removed" or "Reverted" heading.
    /// </summary>
    static List<(string Title, bool Removed)> Titles(string path)
    {
        var titles = new List<(string, bool)>();
        string header = "";
        foreach (string raw in File.ReadLines(path))
        {
            string line = raw.Trim();
            if (line.StartsWith("Title:", StringComparison.Ordinal))
            {
                string title = line["Title:".Length..].Trim();
                if (titles.All(t => t.Item1 != title)) titles.Add((title, header.StartsWith("Removed") || header.StartsWith("Reverted")));
            }
            else if (line.Length > 0 && !line.StartsWith('-') && !raw.StartsWith(' ') && !raw.StartsWith('\t')) header = line;
        }
        return titles;
    }

    /// <summary>
    /// The installed mod a changelog title names: same letters and digits, or one starting with the other (six or more of them).
    /// </summary>
    static string? Installed(string title, IEnumerable<string> mods)
    {
        string t = Letters(title);
        return mods.FirstOrDefault(m => Letters(m) == t)
            ?? mods.FirstOrDefault(m => Letters(m) is { Length: >= 6 } l && t.Length >= 6 && (l.StartsWith(t) || t.StartsWith(l)));
    }

    static string Letters(string s) => new([.. s.ToLowerInvariant().Where(char.IsAsciiLetterOrDigit)]);

    [GeneratedRegex(@"^\d+-(.+\.mod)$")]
    private static partial Regex IdFile();

    /// <summary>
    /// One installed mod and how the data covers it.
    /// </summary>
    sealed record Row(string Name, string Path, bool Enabled, ModCoverage Coverage, List<string> Other, List<ChangeSet> Provided,
        Dictionary<string, string> Names)
    {
        public string Verdict => Coverage.Total == 0 ? "no record changes"
            : Coverage.Covered == 0 && Coverage.Differs.Count == 0 ? "unrelated"
            : Coverage.Missing.Count == 0 && Coverage.Differs.Count == 0 && Other.Count == 0 ? "fully integrated"
            : "partly integrated";

        /// <summary>
        /// The mod's added records the data (not the base game) makes again under another id, leaving out dialogue actions: a one-value
        /// record that matches by its value alone.
        /// </summary>
        public List<KeyValuePair<string, string>> Copies => [.. Coverage.Map.Where(m => Names.TryGetValue(m.Key, out string? n) && !n.StartsWith("DialogAction")
            && Coverage.Equivalent.Any(e => e.Mine == m.Value)).OrderBy(m => m.Key, StringComparer.Ordinal)];

        public bool Duplicated => Copies.Count > 0 || Inherited.Count > 0;

        /// <summary>
        /// The mod's entries that reach a record twice: once from the mod, once through an AI package the data adds and makes the record inherit.
        /// </summary>
        public List<string> Inherited { get; init; } = [];
    }

    #region Writing

    static string Write(List<Row> rows, SortedDictionary<string, SortedDictionary<string, int>> origins, Dictionary<string, string> available,
        List<string> enabled, List<DataFile> files, List<(string Title, bool Removed)> titles)
    {
        var md = new StringBuilder();
        md.AppendLine("# Integration report").AppendLine()
            .AppendLine("Generated by `tools/DataLint --integration`. Do not edit by hand.").AppendLine()
            .AppendLine("For every mod the install holds (`data/mods.cfg` and every mod folder, the workshop's included; the three source mods are what")
            .AppendLine("the data is made from and are not listed), each record change it makes to the base game is looked up in this mod's data")
            .AppendLine("(`data/*.json`, after the default conflict decisions):").AppendLine()
            .AppendLine("- **carried**: the data makes the same change on the same record;")
            .AppendLine("- **equivalent**: the data makes it through a record it adds with the same type and fields under another id (references")
            .AppendLine("  compared through that mapping, the data's record holding at least the mod's entries); both apply while the mod is enabled")
            .AppendLine("  unless the data's change sets defer to it;")
            .AppendLine("- **in base**: the mod adds a copy of a base record, and the base already holds that entry;")
            .AppendLine("- **differs**: the data sets the same thing to another value;")
            .AppendLine("- **missing**: the data does not make the change.").AppendLine()
            .AppendLine("A mod is **removable** only when every change is carried, equivalent or in base, and its folder holds nothing a data phase")
            .AppendLine("cannot carry (level data, meshes, textures, xml, lua, code). Coverage is by the data: a carried set that another mod in")
            .AppendLine("the load order changes is still skipped at run time, so check the game's log after removing a mod, and the sets only apply")
            .AppendLine("while their source, kind and heading toggles are on (the defaults).").AppendLine();

        var related = rows.Where(r => r.Verdict is "fully integrated" or "partly integrated").ToList();
        var removable = related.Where(r => r.Verdict == "fully integrated").ToList();
        md.AppendLine("## Removable").AppendLine();
        if (removable.Count == 0) md.AppendLine("None.").AppendLine();
        else
        {
            md.AppendLine("| Mod | Enabled | Changes | Carried | Equivalent | In base |").AppendLine("|---|---|---|---|---|---|");
            foreach (var r in removable)
                md.AppendLine($"| {r.Name} | {Yes(r.Enabled)} | {r.Coverage.Total} | {r.Coverage.Carried.Count} | {r.Coverage.Equivalent.Count} | {r.Coverage.InBase.Count} |");
            md.AppendLine();
        }

        var bundled = titles.Select(t => Installed(t.Title, available.Keys)).Concat(origins.Keys.Select(o => o[..^4])).OfType<string>()
            .ToHashSet(StringComparer.Ordinal);
        md.AppendLine("## Keep").AppendLine().AppendLine("Mods the data covers in part: what is missing, so the mod stays.").AppendLine();
        foreach (var r in rows.Where(r => bundled.Contains(r.Name) && r.Verdict is "no record changes" or "unrelated"))
        {
            md.AppendLine($"- **{r.Name}**{(r.Enabled ? "" : " (installed, not enabled)")}: a source took it in, but it makes no record change the data "
                + $"could carry{(r.Other.Count > 0 ? $"; what it ships is {Esc(string.Join(", ", r.Other))}, which a data phase cannot carry" : "")}.");
        }
        md.AppendLine();
        md.AppendLine("| Mod | Enabled | Changes | Covered | Differs | Missing | Other content |").AppendLine("|---|---|---|---|---|---|---|");
        foreach (var r in related.Where(r => r.Verdict == "partly integrated").OrderByDescending(r => r.Coverage.Covered))
        {
            md.AppendLine($"| {r.Name} | {Yes(r.Enabled)} | {r.Coverage.Total} | {r.Coverage.Covered} | {r.Coverage.Differs.Count} | "
                + $"{r.Coverage.Missing.Count} | {(r.Other.Count == 0 ? "none" : Esc(string.Join(", ", r.Other)))} |");
        }
        md.AppendLine();

        md.AppendLine("## Duplicates").AppendLine().AppendLine("Mods whose added records the data adds again under its own ids (same type and fields). While such a mod")
            .AppendLine("is enabled both copies apply, unless the data's sets defer to it (`providedBy`). Also listed: entries that reach a record twice,")
            .AppendLine("once from the mod and once through an AI package the data adds and makes that record inherit.").AppendLine();
        var dups = related.Where(r => r.Duplicated).ToList();
        if (dups.Count == 0) md.AppendLine("None.").AppendLine();
        foreach (var r in dups)
        {
            md.AppendLine($"### {r.Name}{(r.Enabled ? " (enabled)" : " (installed, not enabled)")}").AppendLine();
            foreach (var g in r.Copies)
                md.AppendLine($"- its {r.Names[g.Key]} (`{g.Key}`) = the data's {r.Names.GetValueOrDefault(g.Value, "record")} (`{g.Value}`)");
            var deferring = files.SelectMany(f => f.ChangeSets).Where(c => c.ProvidedBy?.Contains(r.Name + ".mod") == true).ToList();
            md.AppendLine().AppendLine($"It makes every edit of {r.Provided.Count} change sets itself, at least one under its own ids ({r.Provided.Sum(c => c.Edits.Count)} edits); "
                + (deferring.Count == 0 ? "none of them defers to it." : $"{deferring.Count} defer to it while it is enabled (`providedBy`)."));
            foreach (var c in r.Provided) md.AppendLine($"- `{c.Id}`{(deferring.Contains(c) ? " (defers)" : "")}");
            md.AppendLine();
            if (r.Inherited.Count > 0)
            {
                md.AppendLine($"Entries that reach a record twice, once from {r.Name} and once through an AI package the data adds (not deferred: the")
                    .AppendLine("package also carries other entries the record needs):").AppendLine();
                foreach (string line in r.Inherited) md.AppendLine($"- {line}");
                md.AppendLine();
            }
        }

        md.AppendLine("## Details").AppendLine();
        foreach (var r in related)
        {
            md.AppendLine($"### {r.Name}").AppendLine()
                .AppendLine($"{(r.Enabled ? "Enabled in mods.cfg" : "Installed, not enabled")}; `{r.Path}`. **{r.Verdict}**: {r.Coverage.Total} changes, "
                    + $"{r.Coverage.Carried.Count} carried, {r.Coverage.Equivalent.Count} equivalent, {r.Coverage.InBase.Count} in base, "
                    + $"{r.Coverage.Differs.Count} differ, {r.Coverage.Missing.Count} missing.").AppendLine();
            if (r.Other.Count > 0) md.AppendLine($"- Other content (not carried): {Esc(string.Join(", ", r.Other))}.");
            var sets = r.Coverage.Carried.Select(c => c.Set.Id).Concat(r.Coverage.Equivalent.Select(c => c.Set.Id)).Distinct().ToList();
            if (sets.Count > 0) md.AppendLine($"- Carried by {sets.Count} change sets, e.g. {string.Join(", ", sets.Take(4).Select(s => $"`{s}`"))}.");
            foreach (var (s, set, ours) in r.Coverage.Differs.Take(15))
                md.AppendLine($"- differs: {Describe(s.Edit)} is {RecordValues.Text(s.Edit.New)} there, {ours} in `{set.Id}`.");
            if (r.Coverage.Differs.Count > 15) md.AppendLine($"- … and {r.Coverage.Differs.Count - 15} more that differ.");
            foreach (var s in r.Coverage.Missing.Take(15)) md.AppendLine($"- missing: {Describe(s.Edit)} → {RecordValues.Text(s.Edit.New)}.");
            if (r.Coverage.Missing.Count > 15) md.AppendLine($"- … and {r.Coverage.Missing.Count - 15} more missing.");
            md.AppendLine();
        }

        md.AppendLine("## Mods the sources bundled").AppendLine()
            .AppendLine("### Named by the ids of the records the data adds").AppendLine()
            .AppendLine("Read from the ids of the records the data adds (`<n>-<file>.mod` names the file that first made a record): the mods the three")
            .AppendLine("sources merged in, and whether the install holds them.").AppendLine();
        md.AppendLine("| Bundled mod | Records added, by source | Installed | Enabled |").AppendLine("|---|---|---|---|");
        foreach (var (origin, by) in origins)
        {
            string stem = origin[..^4];
            md.AppendLine($"| {Esc(stem)} | {string.Join(", ", by.Select(b => $"{b.Key} {b.Value}"))} | {Yes(available.ContainsKey(stem))} | {Yes(enabled.Contains(stem))} |");
        }
        md.AppendLine();

        md.AppendLine("### Named in the Unofficial Patches' changelog").AppendLine()
            .AppendLine("Each mod its changelog takes in (`Title:` lines), and the installed mod of that name, if any (matched by letters and digits, or one name starting with the other).")
            .AppendLine("The data holds the Unofficial Patches' record changes for these, apart from what it leaves out (`left-out-assets.md`, the")
            .AppendLine("Slopeless part); level data, meshes and textures are never carried.").AppendLine();
        md.AppendLine("| Changelog title | Installed as | Enabled | Verdict |").AppendLine("|---|---|---|---|");
        foreach (var (title, removed) in titles)
        {
            string? mod = Installed(title, available.Keys);
            var row = mod is null ? null : rows.Find(r => r.Name == mod);
            string verdict = mod is null ? "" : row is null ? "a source mod" : $"{row.Verdict} ({row.Coverage.Covered} of {row.Coverage.Total} changes)";
            md.AppendLine($"| {Esc(title)}{(removed ? " (removed or reverted by the Unofficial Patches)" : "")} | {(mod is null ? "not installed" : Esc(mod))} | "
                + $"{(mod is null ? "" : Yes(enabled.Contains(mod)))} | {verdict} |");
        }
        md.AppendLine();

        var unrelated = rows.Where(r => r.Verdict is "unrelated" or "no record changes").ToList();
        md.AppendLine("## Unrelated").AppendLine()
            .AppendLine($"{unrelated.Count} installed mods make none of the data's changes ({unrelated.Count(r => r.Enabled)} of them enabled). This mod leaves")
            .AppendLine("them alone: its change sets apply only where a record still holds the base game's value.").AppendLine();
        return md.ToString();
    }

    static string Describe(Edit e) => e.Op switch
    {
        EditOps.Field => $"{e.RecordType} '{e.RecordName.Trim()}' `{e.Field}`",
        EditOps.Reference => $"{e.RecordType} '{e.RecordName.Trim()}' `{e.List}` entry {e.TargetName?.Trim() ?? e.Target}",
        EditOps.AddRecord => $"added {e.RecordType} '{e.RecordName.Trim()}' (`{e.Record}`)",
        EditOps.RemoveRecord => $"removed {e.RecordType} '{e.RecordName.Trim()}'",
        EditOps.Rename => $"{e.RecordType} '{e.RecordName.Trim()}' name",
        _ => $"{e.RecordType} '{e.RecordName.Trim()}' {e.Op} {e.Instance}",
    };

    static string Yes(bool b) => b ? "yes" : "no";

    static string Esc(string s) => s.Replace("|", "\\|");

    #endregion
}
