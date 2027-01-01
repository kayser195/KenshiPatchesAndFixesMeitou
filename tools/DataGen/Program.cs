using System.Security.Cryptography;
using System.Text.Json;
using DataGen;
using KenshiPatchesAndFixesMeitou.Model;
using Meitou.Content;
using Meitou.Data;
using Meitou.Data.Fcs;

// tools/DataGen: generates the mod's data files and conflict report from the three source mods and the small mods taken in whole, diffed
// against the merged base game, and this mod's own sets (data/meitou.json, data/longercontracts.json) and Foodcube picture (icons/).
// Usage: dotnet run --project tools/DataGen -- [--game <Kenshi folder>] [--sources <folder holding the source mod folders>] [--out <mod folder>]
var options = Options.Parse(args);
Environment.SetEnvironmentVariable("KENSHI_PATH", options.Game);
var install = GameInstall.Locate() ?? throw new InvalidOperationException($"no Kenshi install at {options.Game}");
var db = GameDatabase.Load(LoadOrder.BaseGame(install));
// The data as it stood: the sets of a taken-in mod no longer installed are carried from it (Previous).
var previousData = Previous.Load(options.Out);
// The storage sources are read from the Workshop folder; once taken in they are carried when removed. Checked before anything is written.
var mods = LoadOrder.FindMods(install);
foreach (var (name, key) in new[] { (StorageSources.FarmName, StorageSources.FarmKey), (StorageSources.DoubledName, StorageSources.DoubledKey),
    (StorageSources.CubicMod, StorageSources.CubicKey), (StorageSources.DummyMod, StorageSources.DummyKey) })
{
    if (!mods.ContainsKey(name) && !previousData.ContainsKey(key))
        throw new InvalidOperationException($"{name} is not installed and there is no data/{key}.json yet: subscribe to it so DataGen can read "
            + "its .mod (nothing was written)");
}
Console.WriteLine($"base game: {db.Records.Count} records from {string.Join(", ", db.Files)}");

if (args.Contains("--add"))
{
    AddSmall.Run(options, db, mods, previousData, Hash);
    return;
}

// Sources in load order: Crunk's description says it is meant to load after the Unofficial Patches.
Source[] sources =
[
    new("upk", "Unofficial Patches for Kenshi", "Unofficial Patches for Kenshi", "Unofficial Patches for Kenshi.mod"),
    new("shidan", "Shidan's Tweaks & Fixes", "Shidan's Tweaks & Fixes", "Shidan's Tweaks & Fixes.mod"),
    new("crunk", "Crunk Tweak Compilation", "CrunkTweakCompilation", "CrunkTweakCompilation.mod"),
];
// The Unofficial Patches' changelog and credits label its change sets and the parts of Shidan's it took in, and name Slopeless's records.
string upkFolder = Path.Combine(options.Sources, sources[0].Folder);
var changelog = Changelog.Read(Path.Combine(upkFolder, "Changelog.txt"), Path.Combine(upkFolder, "Credits.txt"));
SourceCategories.Index(db);
LeftOut.SlopelessRecords = [.. changelog.Where(c => c.Label.StartsWith("Slopeless", StringComparison.Ordinal)).SelectMany(c => c.Records)];
Console.WriteLine($"changelog: {changelog.Count} entries naming records; {LeftOut.SlopelessRecords.Count} records under Slopeless");

var read = sources.Select(s => (s, Statements: LeftOut.Filter(s.Key, Statements.Read(s.Key, FcsReader.ReadFile(s.PathIn(options.Sources)), db)))).ToList();
foreach (var (s, list) in read) Console.WriteLine($"{s.Key}: {list.Count} statements, {list.Count(x => x.Changes)} changes");
var upkAdds = read[0].Statements.Where(x => x.Edit.Op == EditOps.AddRecord).Select(x => x.Edit.Record).ToHashSet(StringComparer.Ordinal);
foreach (var (copy, kept) in LeftOut.ShidanCopies.Where(c => !upkAdds.Contains(c.Value)))
    throw new InvalidOperationException($"shidan's {copy} is left out as a copy of {kept}, which the Unofficial Patches no longer adds");
Console.WriteLine($"shidan: {LeftOut.ShidanCopies.Count} records the Unofficial Patches also adds left out, {LeftOut.Duplicates.Count} changes in all");
foreach (var s in LeftOut.DeadHive)
    Console.WriteLine($"left out by user decision (0.2.1, Dead Hive race group): {s.Source}:{s.Key} ({s.Edit.RecordName}, {s.Edit.Op})");
foreach (var (reason, s) in LeftOut.LeftOutByUser)
    Console.WriteLine($"left out by user decision: {s.Source}:{s.Key} ({s.Edit.RecordName}): {reason}");
// 0.2.0: the 29 small mods taken in whole (SmallMods), from the Workshop folder; Splints' edits mapped onto the Unofficial Patches' task (11a).
var small = SmallMods.ReadAll(mods, previousData, db);
string splintTask = "";
for (int i = 0; i < small.Count; i++)
{
    if (small[i].Mod.Key == "splints" && small[i].Path is not null)
        small[i] = small[i] with { Statements = SmallMods.Splints(small[i].Statements, read[0].Statements, out splintTask) };
}


// Stage 2: the data files of all three, each set whose file the game lacks left out (left-out-assets.md).
var assetReport = new List<(Source Source, List<AssetUse> Uses, List<ChangeSet> Dropped)>();
var included = new Dictionary<string, HashSet<string>>();
foreach (var (source, statements) in read)
{
    (string[] headings, Func<Edit, IReadOnlyList<Edit>, Rule> rule) = source.Key switch
    {
        "crunk" => (CrunkCategories.Headings, (Func<Edit, IReadOnlyList<Edit>, Rule>)((e, all) => CrunkCategories.Of(e, all, db))),
        "upk" => (SourceCategories.UpkHeadings, (e, _) => SourceCategories.Upk(e, changelog)),
        _ => (SourceCategories.ShidanHeadings, (e, _) => SourceCategories.Shidan(e, changelog)),
    };
    var (file, uses, dropped) = WriteData(options.Out, source, statements, db, options, headings, rule);
    assetReport.Add((source, uses, dropped));
    included[source.Key] = [.. file.ChangeSets.SelectMany(c => c.Edits).Select(EditKeys.Of)];
}

// Stage 3 (0.2.0): the small mods' data files, each one source of its own; a mod no longer installed keeps its earlier file whole.
var otherMods = new Dictionary<string, List<Statement>?>(StringComparer.OrdinalIgnoreCase);
List<Statement>? Other(string file)
{
    if (otherMods.TryGetValue(file, out var cached)) return cached;
    string stem = Path.GetFileNameWithoutExtension(file);
    return otherMods[file] = mods.TryGetValue(stem, out string? path) ? Statements.Read(stem, FcsReader.ReadFile(path), db) : null;
}
var smallFiles = new List<DataFile>();
var smallCompared = new List<(string Source, List<Statement> Statements)>();
foreach (var r in small)
{
    var notes = new List<string>();
    DataFile file;
    // 0.2.3: data/hardlabor.json holds only Hard labor uses strength's mine storage, on the base game's jobs, written by hand: carried as is.
    if (r.Path is null || r.Mod.Key == "hardlabor")
    {
        file = previousData[r.Mod.Key];
        Console.WriteLine($"  {r.Mod.File} is not installed: data/{r.Mod.Key}.json carried from the earlier data ({file.ChangeSets.Count} sets)");
        smallCompared.Add((r.Mod.Key, [.. file.ChangeSets.SelectMany(c => c.Edits).Select(e => new Statement(r.Mod.Key, e, true))]));
    }
    else
    {
        file = SmallMods.Build(r, db, options.Game, Other, Hash, out var uses, out var dropped, notes);
        assetReport.Add((new Source(r.Mod.Key, r.Mod.Title, Path.GetDirectoryName(r.Path)!, r.Mod.File), uses, dropped));
        var kept = file.ChangeSets.SelectMany(c => c.Edits).Select(EditKeys.Of).ToHashSet(StringComparer.Ordinal);
        smallCompared.Add((r.Mod.Key, [.. r.Statements.Where(x => !x.Changes || kept.Contains(x.Key))]));
    }
    smallFiles.Add(file);
    Console.WriteLine($"data/{r.Mod.Key}.json: {file.ChangeSets.Count} change sets, {file.ChangeSets.Sum(c => c.Edits.Count)} edits"
        + $" ({file.ChangeSets.Sum(c => c.Edits.Count(e => e.BuildsOn is not null))} built on another mod's value)");
    foreach (string note in notes) Console.WriteLine("  note: " + note);
}
// Splints (11a): its entries need the Unofficial Patches' set adding the task they name.
if (splintTask.Length > 0)
{
    string upkTaskSet = JsonSerializer.Deserialize<DataFile>(File.ReadAllText(Path.Combine(options.Out, "data", "upk.json")), Formats.Json)!.ChangeSets
        .Single(c => c.Edits.Any(e => e.Op == EditOps.AddRecord && e.Record == splintTask)).Id;
    foreach (var set in smallFiles.Single(f => f.Source == "splints").ChangeSets) set.Requires = [upkTaskSet];
}

// Conflicts over what the data holds: each source's changes that made it into its data file, and its statements that keep a base value.
string conflictsPath = Path.Combine(options.Out, "conflicts.json");
var previous = File.Exists(conflictsPath) ? JsonSerializer.Deserialize<ConflictFile>(File.ReadAllText(conflictsPath), Formats.Json) : null;
var compared = read.Select(r => (r.s.Key, Statements: r.Statements.Where(x => !x.Changes || included[r.s.Key].Contains(x.Key)).ToList())).ToList();
compared.AddRange(smallCompared);
var conflicts = Conflicts.Find(compared, previous);
// The decisions on the conflicts with the small mods (user decisions 2a, 3a, 4c, 10a, 14a, 15a: SmallMods.InternalRules).
SmallMods.Decide(conflicts);
File.WriteAllText(conflictsPath, JsonSerializer.Serialize(conflicts, Formats.Json) + "\n");
File.WriteAllText(Path.Combine(options.Out, "conflicts.md"), Report.Markdown(conflicts,
    [.. sources, .. SmallMods.All.Select(m => new Source(m.Key, m.Title, "", m.File))], LeftOut.Lines));
Console.WriteLine($"conflicts: {conflicts.Conflicts.Count}, identical changes: {conflicts.Identical.Count}, records edited by all: {conflicts.EditedByAll.Count}");
var before = previous?.Conflicts.Select(c => c.Key).ToHashSet() ?? [];
foreach (var c in conflicts.Conflicts.Where(c => !before.Contains(c.Key))) Console.WriteLine($"  NEW conflict {c.Key} ({c.RecordName}, {c.Field})");
foreach (var c in previous?.Conflicts.Where(c => conflicts.Conflicts.All(n => n.Key != c.Key)) ?? []) Console.WriteLine($"  GONE conflict {c.Key} ({c.RecordName})");

// Stage 4: this mod's own sets (data/meitou.json): what a mod the sources took in still lacks, and text the sources fix only with their files.
var files = sources.Select(s => JsonSerializer.Deserialize<DataFile>(File.ReadAllText(Path.Combine(options.Out, "data", s.Key + ".json")), Formats.Json)!)
    .ToList();
var coverage = new Coverage(files, conflicts, db);
var installed = LoadOrder.FindMods(install);
string? ggasPath = installed.GetValueOrDefault("GuardsGiveAShit");
var complete = ggasPath is null
    ? Previous.Sets(previousData, MeitouSource.Key, c => c.Category == MeitouSource.Ai && c.Id.EndsWith("/complete", StringComparison.Ordinal),
        "GuardsGiveAShit is not installed", ["GuardsGiveAShit.mod"])
    : GuardsSets(ggasPath, coverage, db);

static List<ChangeSet> GuardsSets(string ggasPath, Coverage coverage, GameDatabase db)
{
var ggas = Statements.Read("GuardsGiveAShit", FcsReader.ReadFile(ggasPath), db);
var ggasCoverage = coverage.Of("GuardsGiveAShit.mod", ggas);
return MeitouSource.Complete(ggasCoverage, coverage, db, e => e.Op == EditOps.AddRecord
        ? $"Guards Give a Shit's '{e.RecordName.Trim()}' AI package, added under that mod's own id so this mod carries all of GuardsGiveAShit.mod "
            + "and it can be removed. Nothing in that mod or the base game uses this package, so it changes nothing in game. Left out while "
            + "GuardsGiveAShit.mod is in your load order."
        : $"Guards Give a Shit's rescue addon on '{e.RecordName.Trim()}': guards on town shifts come to rescue and patch up the downed, like "
            + "the other guard and shop packages. GuardsGiveAShit.mod gives this package the addon and the Unofficial Patches' changelog lists "
            + "it, but the Unofficial Patches' file lacks the edit; it inherits the Unofficial Patches' copy of the addon, like the other "
            + "packages. Left out while GuardsGiveAShit.mod is in your load order (that mod gives the package its own addon).",
    e => e.Op == EditOps.AddRecord && !ggas.Any(x => x.Edit.Target == e.Record || x.Edit.Content?.References.Any(r => r.Target == e.Record) == true)
        ? "No record names this AI package (in GuardsGiveAShit.mod or the base game)." : null);
}
// 0.2.0: Fix Portrate's character portraits are no longer carried (the user removed them); Crunk's animal portraits stay (decision D5a).
var meitou = MeitouSource.Build(db, assetReport.SelectMany(a => a.Dropped), [.. complete],
    $"written by tools/DataGen from {(ggasPath is not null ? $"GuardsGiveAShit.mod ({Hash(ggasPath)})" : "GuardsGiveAShit.mod's sets carried from the earlier data")}, "
        + $"the sources' left-out sets and {string.Join(", ", db.Files)}");
files.Add(meitou);

// The small mods' files, and this mod's own longer mercenary contracts (Contracts, from the base game alone), after this mod's own sets.
var taken = files.SelectMany(f => f.ChangeSets).SelectMany(c => c.Edits).Select(EditKeys.Of).ToHashSet(StringComparer.Ordinal);
files.AddRange(smallFiles);
// The earlier sources (the compilations, this mod's own, the small mods), for their fixes on the menus' options.
var contracts = Contracts.Build(db, [.. files], out var plans);
foreach (var plan in plans)
    Console.WriteLine($"contracts: {plan.Label}: {string.Join(", ", plan.Options.OrderBy(o => o.Hours).Select(o => $"{o.Hours} h {o.Price}"))} = {plan.PerDay} a day; "
        + $"{plan.Step}; adds {string.Join(", ", plan.NewHours.Select(h => $"{h} h {plan.PerDay * h / 24}"))}");
files.Add(contracts);

// Stage 5: the sets standalone mods make themselves, left out while such a mod is in the load order.
var standaloneNotes = new List<string>();
Standalone.Mark(files, new Coverage(files, conflicts, db), install, db, standaloneNotes, previousData);
if (splintTask.Length > 0 && mods.ContainsKey("Splints")
    && smallFiles.Single(f => f.Source == "splints").ChangeSets.Any(c => c.ProvidedBy?.Contains("Splints.mod") != true))
    throw new InvalidOperationException("splints: a set is not marked as provided by Splints.mod: review decision 11a");

// Stage 6: two storage mods taken in whole, each a source of its own (StorageSources), read from the Workshop folder. None may edit what the
// data above already edits: such an overlap is a conflict to decide first.
string? farmPath = installed.GetValueOrDefault(StorageSources.FarmName), doubledPath = installed.GetValueOrDefault(StorageSources.DoubledName),
    forgottenPath = installed.GetValueOrDefault(StorageSources.Forgotten);
const string OnForgottenLabel = "/on-forgotten-buildings";
var farmSets = farmPath is null
    ? Previous.Sets(previousData, StorageSources.FarmKey, _ => true, $"{StorageSources.FarmName} is not installed", [])
    : StorageSources.Farm(Statements.Read(StorageSources.FarmName, FcsReader.ReadFile(farmPath), db));
int noOps = 0;
var doubledSets = doubledPath is null
    ? Previous.Sets(previousData, StorageSources.DoubledKey, c => !c.Id.EndsWith(OnForgottenLabel, StringComparison.Ordinal),
        $"{StorageSources.DoubledName} is not installed", [])
    : StorageSources.Doubled(Statements.Read(StorageSources.DoubledName, FcsReader.ReadFile(doubledPath), db), out noOps);
var onForgotten = forgottenPath is null
    ? Previous.Sets(previousData, StorageSources.DoubledKey, c => c.Id.EndsWith(OnForgottenLabel, StringComparison.Ordinal),
        $"{StorageSources.Forgotten} is not installed", [])
    : StorageSources.OnForgottenBuildings(Statements.Read(StorageSources.Forgotten, FcsReader.ReadFile(forgottenPath), db),
        doubledSets.Select(c => c.Edits[0].Record).ToHashSet(StringComparer.Ordinal), db);
Console.WriteLine($"{StorageSources.FarmName}: {farmSets.Count} sets; {StorageSources.DoubledName}: {doubledSets.Count} sets, {noOps} removals of "
    + $"instances the base game lacks dropped; {onForgotten.Count} sets doubling on top of {StorageSources.Forgotten}");
// Cubic Cubes: the Foodcube's width; its icon (a file only its folder holds) left out alone and listed in left-out-assets.md.
string? cubicPath = installed.GetValueOrDefault(StorageSources.CubicMod);
List<ChangeSet> cubicSets;
if (cubicPath is null)
{
    cubicSets = Previous.Sets(previousData, StorageSources.CubicKey, _ => true, $"{StorageSources.CubicMod} is not installed", []);
}
else
{
    var cubicStatements = Statements.Read(StorageSources.CubicMod, FcsReader.ReadFile(cubicPath), db);
    foreach (var x in cubicStatements) x.Edit.Id = $"{StorageSources.CubicKey}:{EditKeys.Of(x.Edit)}";
    var cubicUses = Assets.Check(cubicStatements.Where(x => x.Changes).Select(x => x.Edit), options.Game, Path.GetDirectoryName(cubicPath)!, db,
        StorageSources.CubicMod);
    cubicSets = StorageSources.Cubic(cubicStatements, cubicUses.Where(u => u.Missing).Select(u => u.Edit.Id).ToHashSet(), out var cubicDropped);
    // D4(a): its icon edit, pointed at this mod's own picture cut from the game's (FoodcubeIcon), in a set of its own after the width's; left
    // out while Cubic Cubes is loaded (its own picture is the same).
    cubicSets.Add(StorageSources.CubicIcon(cubicDropped.Single().Edits.Single(), cubicSets.Single()));
}
FoodcubeIcon.Write(options.Game, options.Out);
GorilloFur.Write(options.Game, options.Out);
CoastZones.Write(options.Game, options.Out);
files.Add(GorilloFur.Data());
// Training Dummy (Attack Stat) Tweak: the three melee dummies' skill caps.
string? dummyPath = installed.GetValueOrDefault(StorageSources.DummyMod);
var dummySets = dummyPath is null
    ? Previous.Sets(previousData, StorageSources.DummyKey, c => !c.Id.EndsWith("/" + StorageSources.OtherTrainersLabel, StringComparison.Ordinal),
        $"{StorageSources.DummyMod} is not installed", [])
    : StorageSources.Dummy(Statements.Read(StorageSources.DummyMod, FcsReader.ReadFile(dummyPath), db));
// The other training buildings, at the melee dummies' caps by tier: this mod's own sets, from the base game alone.
var otherTrainers = StorageSources.OtherTrainers(db, dummySets.Select(c => c.Edits[0].Record).ToHashSet(StringComparer.Ordinal), out _);
Console.WriteLine($"{StorageSources.DummyName}: {dummySets.Count} sets; {otherTrainers.Count} sets for the other training buildings");
dummySets = [.. dummySets, .. otherTrainers];
string assetMarkdown = AssetReport.Markdown(assetReport, LeftOut.Dropped);
File.WriteAllText(Path.Combine(options.Out, "left-out-assets.md"), assetMarkdown);

SmallMods.CheckAgainst(smallFiles, [.. farmSets, .. doubledSets, .. onForgotten, .. cubicSets, .. dummySets]);
foreach (var (key, name, file, sets, from) in new[]
{
    (StorageSources.FarmKey, StorageSources.FarmName, StorageSources.FarmName + ".mod", farmSets,
        farmPath is null ? null : $"Fixed Farm Storage.mod ({Hash(farmPath)})"),
    (StorageSources.DoubledKey, StorageSources.DoubledName, StorageSources.DoubledName + ".mod", [.. doubledSets, .. onForgotten],
        doubledPath is null || forgottenPath is null ? null
            : $"Storage Amount Doubled.mod ({Hash(doubledPath)}); the sets ending on-forgotten-buildings also from Forgotten Buildings.mod ({Hash(forgottenPath)})"),
    (StorageSources.CubicKey, StorageSources.CubicName, "cubic cubes.mod", cubicSets, cubicPath is null ? null : $"cubic cubes.mod ({Hash(cubicPath)})"),
    (StorageSources.DummyKey, StorageSources.DummyName, StorageSources.DummyMod + ".mod", dummySets,
        dummyPath is null ? null
            : $"{StorageSources.DummyMod}.mod ({Hash(dummyPath)}); the sets ending {StorageSources.OtherTrainersLabel} from the base game's training buildings"),
})
{
    foreach (var e in sets.SelectMany(c => c.Edits)) e.Id = $"{key}:{EditKeys.Of(e)}";
    var overlap = sets.SelectMany(c => c.Edits).FirstOrDefault(e => taken.Contains(EditKeys.Of(e)));
    if (overlap is not null) throw new InvalidOperationException($"{name}: {overlap.Id} edits what the data already edits: decide the conflict first");

    files.Add(new DataFile
    {
        Source = key,
        SourceName = name,
        SourceFile = file,
        GeneratedFrom = from is null ? previousData[key].GeneratedFrom : $"{from} diffed against {string.Join(", ", db.Files)} by tools/DataGen",
        LeftOut = key == StorageSources.CubicKey ? []
            : key != StorageSources.DoubledKey ? []
            : doubledPath is null ? previousData[key].LeftOut
            : [$"{key}: {noOps} removals of use-node instances the base game does not have (they change nothing)."],
        ChangeSets = sets,
    });
}
foreach (var file in files)
{
    File.WriteAllText(Path.Combine(options.Out, "data", file.Source + ".json"), JsonSerializer.Serialize(file, Formats.Json) + "\n");
    Console.WriteLine($"data/{file.Source}.json: {file.ChangeSets.Count} change sets, {file.ChangeSets.Sum(c => c.Edits.Count)} edits, "
        + $"{file.ChangeSets.Count(c => c.ProvidedBy is not null)} left out while a standalone mod is loaded");
}
foreach (string note in standaloneNotes) Console.WriteLine("  note: " + note);

/// <summary>
/// Writes one source's data file from its changing statements, leaving out every change set holding an edit whose file the game lacks; returns
/// the file, the files its edits name and the sets left out for them.
/// </summary>
static (DataFile File, List<AssetUse> Uses, List<ChangeSet> Dropped) WriteData(string outDir, Source source, List<Statement> statements,
    GameDatabase db, Options options, string[] headings, Func<Edit, IReadOnlyList<Edit>, Rule> rule)
{
    var notes = new List<string>();
    var edits = statements.Where(s => s.Changes).Select(s => s.Edit).ToList();
    foreach (var e in edits) e.Id = $"{source.Key}:{EditKeys.Of(e)}";

    var uses = Assets.Check(edits, options.Game, Path.Combine(options.Sources, source.Folder), db);
    var missing = uses.Where(u => u.Missing).Select(u => u.Edit.Id).ToHashSet();
    var sets = ChangeSets.Build(source.Key, edits, headings, rule, notes);
    var dropped = sets.Where(c => c.Edits.Any(e => missing.Contains(e.Id))).ToList();
    sets = [.. sets.Except(dropped)];
    NoEffects.Mark(source.Key, sets, []);
    var ids = sets.GroupBy(c => c.Id).FirstOrDefault(g => g.Count() > 1);
    if (ids is not null) throw new InvalidOperationException($"change set id {ids.Key} is made twice");

    var file = new DataFile
    {
        Source = source.Key,
        SourceName = source.Name,
        SourceFile = source.File,
        GeneratedFrom = $"{source.File} ({Hash(source.PathIn(options.Sources))}) diffed against {string.Join(", ", db.Files)} by tools/DataGen",
        LeftOut =
        [
            .. LeftOut.Lines.Where(l => l.StartsWith(source.Key + ":", StringComparison.Ordinal)),
            .. dropped.Count > 0
                ? [$"{source.Key}: {dropped.Count} change sets ({dropped.Sum(c => c.Edits.Count)} edits) that point record fields at files only its own folder holds (left-out-assets.md)."]
                : Array.Empty<string>(),
        ],
        ChangeSets = sets,
    };
    Directory.CreateDirectory(Path.Combine(outDir, "data"));
    File.WriteAllText(Path.Combine(outDir, "data", source.Key + ".json"), JsonSerializer.Serialize(file, Formats.Json) + "\n");

    Console.WriteLine($"data/{source.Key}.json: {file.ChangeSets.Count} change sets, {file.ChangeSets.Sum(c => c.Edits.Count)} edits; "
        + $"left out for files: {dropped.Count} sets, {dropped.Sum(c => c.Edits.Count)} edits ({missing.Count} naming a missing file)");
    foreach (var g in file.ChangeSets.GroupBy(c => c.Category)) Console.WriteLine($"  {g.Key}: {g.Count()} sets, {g.Sum(c => c.Edits.Count)} edits");
    foreach (string note in notes) Console.WriteLine("  note: " + note);
    return (file, uses, dropped);
}

/// <summary>
/// A file's size and SHA-256 prefix.
/// </summary>
static string Hash(string path)
{
    var bytes = File.ReadAllBytes(path);
    return $"{bytes.Length} bytes, sha256 {Convert.ToHexStringLower(SHA256.HashData(bytes))[..16]}";
}

/// <summary>
/// One source mod: its key, published name, folder and data file.
/// </summary>
sealed record Source(string Key, string Name, string Folder, string File)
{
    /// <summary>
    /// The source's data file under <paramref name="sources"/>.
    /// </summary>
    public string PathIn(string sources) => Path.Combine(sources, Folder, File);
}

/// <summary>
/// The command line: the Kenshi folder, the folder holding the source mods' folders, and the mod folder written to.
/// </summary>
sealed record Options(string Game, string Sources, string Out)
{
    /// <summary>
    /// Reads <c>--game</c>, <c>--sources</c> and <c>--out</c>; the mod folder defaults to the one holding this tool, the sources to its parent,
    /// the game to <c>KENSHI_PATH</c>.
    /// </summary>
    public static Options Parse(string[] args)
    {
        string? Arg(string name) => Array.IndexOf(args, name) is int i and >= 0 && i + 1 < args.Length ? args[i + 1] : null;

        string mod = Arg("--out") ?? ModFolder();
        string game = Arg("--game") ?? Environment.GetEnvironmentVariable("KENSHI_PATH")
            ?? throw new ArgumentException("give the Kenshi folder with --game or KENSHI_PATH");
        return new(game, Arg("--sources") ?? Path.GetDirectoryName(Path.GetFullPath(mod))!, Path.GetFullPath(mod));
    }

    /// <summary>
    /// The mod folder: the nearest folder above the working one holding the mod's project file.
    /// </summary>
    static string ModFolder()
    {
        for (var dir = new DirectoryInfo(Directory.GetCurrentDirectory()); dir is not null; dir = dir.Parent)
        {
            if (File.Exists(Path.Combine(dir.FullName, "KenshiPatchesAndFixesMeitou.csproj"))) return dir.FullName;
        }
        throw new ArgumentException("run inside the mod folder or give --out");
    }
}
