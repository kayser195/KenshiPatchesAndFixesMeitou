using KenshiPatchesAndFixesMeitou.Engine;
using KenshiPatchesAndFixesMeitou.Model;
using KenshiPatchesAndFixesMeitou.Settings;
using KenshiPatchesAndFixesMeitou.Ui;
using Meitou.Content;
using Meitou.Data;
using Meitou.Data.Fcs;
using Meitou.Data.Gameplay.Construction;
using Meitou.Modding;

namespace EngineTests;

/// <summary>
/// 0.2.3: "Bigger mine storage" (data/hardlabor.json, key HardLaborStrength). Hard labor uses strength's Strength jobs are gone: the 14
/// buildings it moved stay on the base game's hand mining jobs (Labouring, hunger 1.2), and only its storage, 50, is carried, on those three jobs
/// (the game reads a machine's output storage from its job's first "produces" entry, never from the building).
/// </summary>
static class MineStorageScenarios
{
    const string Source = "hardlabor";

    /// <summary>
    /// The base game's three hand mining jobs: their output item and base "produces" values.
    /// </summary>
    static readonly (string Job, string Item, int[] Base)[] Jobs =
    [
        ("1869-gamedata.base", "1866-gamedata.base", [5, 100, 0]),
        ("1517-gamedata.base", "1515-gamedata.base", [10, 0, 0]),
        ("42251-gamedata.base", "42158-gamedata.base", [5, 0, 0]),
    ];

    /// <summary>
    /// The 14 buildings 0.2.2 moved to the Strength jobs, with their base job.
    /// </summary>
    static readonly (string Building, string Job)[] Fourteen =
    [
        ("14521-rebirth.mod", "1869-gamedata.base"), ("42248-gamedata.base", "1869-gamedata.base"), ("99107-Boneyard Wolf.mod", "1869-gamedata.base"),
        ("1509-gamedata.base", "1517-gamedata.base"), ("2071-gamedata.base", "1517-gamedata.base"), ("2072-gamedata.base", "1517-gamedata.base"),
        ("2073-gamedata.base", "1517-gamedata.base"), ("2074-gamedata.base", "1517-gamedata.base"), ("2075-gamedata.base", "1517-gamedata.base"),
        ("2076-gamedata.base", "1517-gamedata.base"), ("47945-Newwworld.mod", "1517-gamedata.base"), ("47948-Newwworld.mod", "1517-gamedata.base"),
        ("42249-gamedata.base", "42251-gamedata.base"), ("99106-Boneyard Wolf.mod", "42251-gamedata.base"),
    ];

    /// <summary>
    /// The other base-game buildings on those jobs, which share the bigger storage: the unpowered Ore Mine I/II and Stone Resource, and the
    /// drills (Ore Drill I-III; Copper Ore Drill I-III, MeitouClient's own).
    /// </summary>
    static readonly string[] AlsoShare =
    [
        "2056-gamedata.base", "2094-gamedata.base", "42250-gamedata.base", "2096-gamedata.base", "2097-gamedata.base", "2098-gamedata.base",
        "56977-Copper drill.mod", "56978-Copper drill.mod", "56979-Copper drill.mod",
    ];

    static readonly string[] StrengthJobs =
        ["1533634-Hard labor uses strength.mod", "1533635-Hard labor uses strength.mod", "1533636-Hard labor uses strength.mod"];

    public static readonly (string Name, Action<Checks> Run)[] All =
    [
        ("0.2.3 Bigger mine storage on: the 14 mines on their base jobs, Labouring, hunger 1.2, storage 50; nothing else changed", On),
        ("0.2.3 Bigger mine storage off: the jobs and the 14 mines equal the base game", Off),
        ("0.2.3 Bigger mine storage: another mod's storage value stays", OtherModValue),
        ("0.2.3 Bigger mine storage with Hard labor uses strength.mod enabled: its Strength jobs stay, the storage applies, no warning", WithOriginal),
    ];

    static IEnumerable<ChangeSet> Sets(RunResult run) => run.Files.Sources.Where(f => f.Source == Source).SelectMany(f => f.ChangeSets);

    /// <summary>
    /// A record's whole content as text (fields and reference lists, sorted), with <paramref name="skip"/> left out.
    /// </summary>
    static string Dump(GameRecord r, string? skip = null)
    {
        var lines = new List<string> { $"{r.Type} {r.Name}" };
        lines.AddRange(r.Bools.Select(x => $"b {x.Key}={x.Value}"));
        lines.AddRange(r.Ints.Select(x => $"i {x.Key}={x.Value}"));
        lines.AddRange(r.Floats.Select(x => $"f {x.Key}={x.Value}"));
        lines.AddRange(r.Strings.Select(x => $"s {x.Key}={x.Value}"));
        lines.AddRange(r.Filenames.Select(x => $"n {x.Key}={x.Value}"));
        foreach (string list in r.ReferenceLists)
            foreach (var x in r.GetReferences(list))
                if ($"{list} {x.TargetStringId}" != skip) lines.Add($"r {list} {x.TargetStringId} {x.Values}");
        return string.Join("\n", lines.Order(StringComparer.Ordinal));
    }

    static int Capacity(GameDatabase db, string building) => MachineData.From(db, db.Find(building)!)?.Output?.Capacity ?? -1;

    static void On(Checks t)
    {
        var baseGame = Harness.BaseGame();
        var run = Harness.Run(Harness.BaseGame());
        var sets = Sets(run).ToList();
        t.That(sets.Count == 3 && sets.All(s => s.Kind == Kinds.Balance && run.Summary.Outcomes[s.Id] == Outcome.Applied && s.Edits.Count == 1
            && s.Edits[0].Op == EditOps.Reference && s.Edits[0].List == "produces"),
            "3 balance sets, one produces value each, all applied on the base game", string.Join(", ", sets.Select(s => $"{s.Id} {run.Summary.Outcomes[s.Id]}")));
        t.That(StrengthJobs.All(j => run.Data.Find(j) is null), "no Strength job record is added");

        foreach (var (job, item, values) in Jobs)
        {
            var r = run.Data.Find(job)!;
            var p = r.GetReferences("produces")[0];
            t.That(p.TargetStringId == item && p.Values == new ReferenceValues(50, values[1], values[2]),
                $"{r.Name}: produces {item} {p.Values} (base {string.Join(" ", values)}): only the storage is 50");
            t.That(Dump(r, $"produces {item}") == Dump(baseGame.Find(job)!, $"produces {item}") && r.GetInt("stat used") == 3
                && r.GetFloat("hunger rate") == 1.2f, $"{r.Name}: every other value is the base game's (Labouring, hunger 1.2, speed, output)");
        }

        var wrong = new List<string>();
        foreach (var (building, job) in Fourteen)
        {
            var m = MachineData.From(run.Data, run.Data.Find(building)!)!;
            if (Dump(run.Data.Find(building)!) != Dump(baseGame.Find(building)!)) wrong.Add($"{building}: building differs from the base game");
            if (m.Functionality != job || m.Stat != 3 || m.HungerRate != 1.2f || m.Output?.Capacity != 50)
                wrong.Add($"{building}: {m.Functionality} stat {m.Stat} hunger {m.HungerRate} storage {m.Output?.Capacity}");
        }
        t.None(wrong, "the 14 mines: unchanged buildings on their base job, as the game reads them: Labouring, hunger 1.2, storage 50");

        var onJobs = run.Data.OfType(FcsRecordType.Building).Where(r => r.GetReferences("functionality") is [var f, ..]
            && Jobs.Any(j => j.Job == f.TargetStringId)).Select(r => r.StringId).ToHashSet();
        var expected = Fourteen.Select(x => x.Building).Concat(AlsoShare).ToHashSet();
        t.That(onJobs.SetEquals(expected), $"the base game has {expected.Count} buildings on the three jobs: the 14 and the 9 that share the storage",
            string.Join(", ", onJobs.Except(expected).Concat(expected.Except(onJobs))));
        t.None(AlsoShare.Where(b => Capacity(run.Data, b) != 50 || Capacity(baseGame, b) is not (5 or 10)).ToList(),
            "Ore Mine I/II, Stone Resource and the 6 drills: storage 5-10 -> 50 too");
        t.That(run.Problem is null, "the merge check accepts it");
    }

    static void Off(Checks t)
    {
        var baseGame = Harness.BaseGame();
        var run = Harness.Run(Harness.BaseGame(), new PatchSettings { HardLaborStrength = false });
        t.That(Sets(run).All(s => run.Summary.Outcomes[s.Id] == Outcome.Off), "the 3 sets are off");
        t.None(Jobs.Select(j => j.Job).Concat(Fourteen.Select(x => x.Building)).Concat(AlsoShare)
            .Where(id => Dump(run.Data.Find(id)!) != Dump(baseGame.Find(id)!)).ToList(), "the 3 jobs and every building on them equal the base game");
        t.None(Fourteen.Where(x => Capacity(run.Data, x.Building) != Capacity(baseGame, x.Building)
            || MachineData.From(run.Data, run.Data.Find(x.Building)!)!.Functionality != x.Job).Select(x => x.Building).ToList(),
            "the 14 mines keep the base storage (5 / 10) and job");
    }

    static void OtherModValue(Checks t)
    {
        var db = Harness.BaseGame();
        Harness.OtherMod(db, Scenarios.Change(db, "1869-gamedata.base",
            r => r.References["produces"] = [new FcsReference("1866-gamedata.base", 20, 100, 0)]));
        var run = Harness.Run(db);
        var iron = Sets(run).Single(s => s.Edits[0].Record == "1869-gamedata.base");
        t.That(run.Summary.Outcomes[iron.Id] == Outcome.Changed
            && run.Data.Find("1869-gamedata.base")!.GetReferences("produces")[0].Values.Value0 == 20
            && run.Log.Any(l => l.StartsWith($"skipped {iron.Id}", StringComparison.Ordinal)), "Ore mine: another mod's 20 stays, the set is skipped and logged");
        t.That(Sets(run).Where(s => s != iron).All(s => run.Summary.Outcomes[s.Id] == Outcome.Applied), "stone and copper still apply");
    }

    /// <summary>
    /// Loads Hard labor uses strength.mod before this mod: the installed file, or, when it is not installed, its records rebuilt from 0.2.2's
    /// data/hardlabor.json (fixtures/hardlabor-022.json), which carried that mod whole with the same values (its sets counted as already present
    /// with the mod loaded), merged under that mod's file name. That file is another author's data, so it is not in the repository: without it
    /// the scenario skips.
    /// </summary>
    static void LoadOriginal(GameDatabase db, out bool installed)
    {
        installed = LoadOrder.FindMods(GameInstall.Locate()!).ContainsKey("Hard labor uses strength");
        if (installed)
        {
            MeitouScenarios.LoadStandalone(db, "Hard labor uses strength");
            return;
        }
        string path = Path.GetFullPath(Path.Combine(Harness.ModFolder, "../../../tests/EngineTests/fixtures/hardlabor-022.json"));
        if (!File.Exists(path)) throw new MissingModException("Hard labor uses strength");
        var file = System.Text.Json.JsonSerializer.Deserialize<DataFile>(File.ReadAllText(path), Formats.Json)!;
        const string Name = "Hard labor uses strength.mod";
        var info = new ModInfo("Hard labor uses strength", Path.Combine(Path.GetDirectoryName(path)!, Name), ModSource.Local);
        var context = new ModDataContext(info, CodeModManifest.Read(Path.Combine(Harness.ModFolder, "meitou.json")), db);
        var writer = new EditWriter(context);
        foreach (var edit in file.ChangeSets.SelectMany(c => c.Edits)) writer.Write(edit);
        context.Open = false;
        foreach (var change in ModDataChanges.Snapshot(context.Changes)) db.Change(change, Name);
    }

    static void WithOriginal(Checks t)
    {
        var db = Harness.BaseGame();
        LoadOriginal(db, out bool installed);
        var original = Harness.BaseGame();
        LoadOriginal(original, out _);
        t.That(true, installed ? "Hard labor uses strength.mod: the installed file" : "Hard labor uses strength.mod is not installed: its records rebuilt from 0.2.2's data");
        t.That(Fourteen.All(x => StrengthJobs.Contains(MachineData.From(original, original.Find(x.Building)!)!.Functionality)),
            "with it loaded, its 14 buildings are on its Strength jobs (as the mod does)");
        var run = Harness.Run(db);
        t.That(Sets(run).All(s => run.Summary.Outcomes[s.Id] == Outcome.Applied), "the 3 storage sets apply (that mod leaves the base jobs alone)");
        t.None(Fourteen.Where(x => Dump(run.Data.Find(x.Building)!) != Dump(original.Find(x.Building)!)
            || !StrengthJobs.Contains(MachineData.From(run.Data, run.Data.Find(x.Building)!)!.Functionality)).Select(x => x.Building).ToList(),
            "its 14 buildings stay on its own Strength jobs, as that mod sets them");
        t.None(StrengthJobs.Where(j => Dump(run.Data.Find(j)!) != Dump(original.Find(j)!)).ToList(), "its Strength jobs are untouched");
        t.None(AlsoShare.Where(b => Capacity(run.Data, b) != 50).ToList(), "the buildings still on the base jobs get the storage");
        t.That(OriginalMods.Warned(["Hard labor uses strength.mod"], new PatchSettings()).Count == 0,
            "no warning asks to disable it");
        t.That(run.Problem is null, "the merge check accepts it");
    }
}
