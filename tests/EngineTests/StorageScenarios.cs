using KenshiPatchesAndFixesMeitou.Engine;
using KenshiPatchesAndFixesMeitou.Model;
using KenshiPatchesAndFixesMeitou.Settings;
using KenshiPatchesAndFixesMeitou.Troubleshoot;
using KenshiPatchesAndFixesMeitou.Ui;
using Meitou.Content;
using Meitou.Data;
using Meitou.Data.Fcs;

namespace EngineTests;

/// <summary>
/// The small mods taken in whole, each a source of its own: Fixed Farm Storage (data/farmstorage.json), Storage Amount Doubled
/// (data/storagedoubled.json, with the 4 sets doubling on top of Forgotten Buildings) and Cubic Cubes (data/cubiccubes.json).
/// </summary>
static class StorageScenarios
{
    const string Farm = "farmstorage";
    const string Doubled = "storagedoubled";
    const string Cubic = "cubiccubes";
    const string Foodcube = "43959-rebirth.mod";
    const string LargeBarrels = "896-gamedata.base";
    const string Mult = "stackable bonus mult";

    public static readonly (string Name, Action<Checks> Run)[] All =
    [
        ("Fixed Farm Storage: the 6 farms' values match the standalone mod exactly", FarmMatches),
        ("Storage Amount Doubled: the 64 values match the standalone mod exactly", DoubledMatches),
        ("Cubic Cubes: the Foodcube's width matches the mod; its icon is this mod's own 2x2 picture (D4a)", CubicMatches),
        ("the real storage and Foodcube mods loaded: every set already present", RealModsLoaded),
        ("another mod changing one field skips only that set", OtherModSkipsOne),
        ("the 4 Forgotten Buildings stores: doubled without it, on top of it, skipped for a third value", OnForgottenBuildings),
        ("the storage and Foodcube sources: toggles, presets, helper, warning", Toggles),
    ];

    static IEnumerable<ChangeSet> Of(RunResult run, string source) => run.Files.Sources.Where(f => f.Source == source).SelectMany(f => f.ChangeSets);

    static FcsFile File(string mod) => FcsReader.ReadFile(LoadOrder.FindMods(GameInstall.Locate()!).TryGetValue(mod, out var p) ? p : throw new MissingModException(mod));

    static GameDatabase With(params string[] mods)
    {
        var db = Harness.BaseGame();
        foreach (string mod in mods) MeitouScenarios.LoadStandalone(db, mod);
        return db;
    }

    static bool Extra(ChangeSet s) => s.Id.EndsWith("/on-forgotten-buildings", StringComparison.Ordinal);

    static void FarmMatches(Checks t)
    {
        var file = File("Fixed Farm Storage");
        var run = Harness.Run(Harness.BaseGame());
        var reference = With("Fixed Farm Storage");
        var sets = Of(run, Farm).ToList();
        t.That(sets.Count == 6 && sets.All(s => s.Kind == Kinds.Fix && s.Category == "Farm storage sizes" && run.Summary.Outcomes[s.Id] == Outcome.Applied),
            $"6 fix sets under Farm storage sizes, all applied on the base game ({sets.Count})");
        var wrong = new List<string>();
        int compared = 0;
        foreach (var record in file.Records)
            foreach (var (list, refs) in record.References)
                foreach (var r in refs)
                {
                    compared++;
                    var mine = run.Data.Find(record.StringId)!.GetReferences(list).Single(x => x.TargetStringId == r.TargetStringId).Values;
                    var theirs = reference.Find(record.StringId)!.GetReferences(list).Single(x => x.TargetStringId == r.TargetStringId).Values;
                    var want = new ReferenceValues(r.Value0, r.Value1, r.Value2);
                    if (mine != want || theirs != want) wrong.Add($"{record.Name} {list} {r.TargetStringId}: ours {mine}, the mod's {want}, merged {theirs}");
                }
        t.That(compared == 6, $"the mod's file sets 6 reference values ({compared})");
        t.None(wrong, "every produces value equals the one the standalone mod sets");
        var baseGame = Harness.BaseGame();
        t.That(sets.All(s => run.Data.Find(s.Edits[0].Record)!.GetReferences("produces")[0].Values.Value0
            > baseGame.Find(s.Edits[0].Record)!.GetReferences("produces")[0].Values.Value0), "each farm stores more than in the base game");
    }

    static void DoubledMatches(Checks t)
    {
        var file = File("Storage Amount Doubled");
        var run = Harness.Run(Harness.BaseGame());
        var reference = With("Storage Amount Doubled");
        var sets = Of(run, Doubled).Where(s => !Extra(s)).ToList();
        t.That(sets.Count == 64 && sets.All(s => s.Kind == Kinds.Balance && s.Category == "Storage amount doubled" && s.Edits.Count == 1
            && run.Summary.Outcomes[s.Id] == Outcome.Applied), $"64 balance sets of one edit, all applied ({sets.Count})");
        var wrong = new List<string>();
        int compared = 0;
        foreach (var record in file.Records.Where(r => r.Floats.ContainsKey(Mult)))
        {
            compared++;
            float value = record.Floats[Mult], mine = run.Data.Find(record.StringId)!.GetFloat(Mult), theirs = reference.Find(record.StringId)!.GetFloat(Mult);
            if (mine != value || theirs != value) wrong.Add($"{record.Name}: ours {mine}, the mod's {value}, merged {theirs}");
        }
        t.That(compared == 64, $"the mod sets 64 stack multipliers ({compared})");
        t.None(wrong, "every multiplier equals the one the standalone mod sets");
        int removals = file.Records.Sum(r => r.Instances.Count(i => i.IsRemoved));
        t.That(removals == 28 && run.Files.Sources.Single(f => f.Source == Doubled).LeftOut.Single().Contains("28 removals"),
            $"its {removals} removals of instances the base game lacks are left out and noted");
    }

    static void CubicMatches(Checks t)
    {
        var file = File("cubic cubes");
        var run = Harness.Run(Harness.BaseGame());
        var sets = Of(run, Cubic).ToList();
        var set = sets.Single(s => s.Edits[0].Field == "inventory footprint width");
        var icon = sets.Single(s => s != set);
        var cube = run.Data.Find(Foodcube)!;
        var record = file.Records.Single();
        t.That(sets.Count == 2 && sets.All(s => s.Kind == Kinds.Balance && s.Category == "Foodcube size" && run.Summary.Outcomes[s.Id] == Outcome.Applied),
            "two balance sets under Foodcube size (the width and the icon), applied on the base game");
        int width = record.Ints["inventory footprint width"];
        t.That(cube.GetInt("inventory footprint width") == width && width < Harness.BaseGame().Find(Foodcube)!.GetInt("inventory footprint width"),
            "the Foodcube takes the narrower width the mod's file sets");
        const string Mine = @".\mods\KenshiPatchesAndFixesMeitou\icons\Foodcube_2x2.png";
        t.That(record.Filenames.ContainsKey("icon") && record.Filenames["icon"] != Mine && cube.Filenames["icon"] == Mine,
            $"the icon points at this mod's own picture ({cube.Filenames["icon"]}), not Cubic Cubes' ({record.Filenames["icon"]})");
        t.That(set.Edits.Count == 1 && icon.Edits.Count == 1 && icon.Edits[0].Field == "icon" && icon.Requires!.SequenceEqual([set.Id])
            && icon.ProvidedBy!.SequenceEqual(["cubic cubes.mod"]), "the icon set needs the width set and is left out while Cubic Cubes is loaded");
        string png = Path.Combine(Harness.ModFolder, "icons", "Foodcube_2x2.png");
        byte[] head = System.IO.File.Exists(png) ? System.IO.File.ReadAllBytes(png)[..24] : [];
        t.That(head.Length == 24 && System.Buffers.Binary.BinaryPrimitives.ReadInt32BigEndian(head.AsSpan(16)) == 50
            && System.Buffers.Binary.BinaryPrimitives.ReadInt32BigEndian(head.AsSpan(20)) == 50, "the mod folder holds icons/Foodcube_2x2.png, 50x50");
    }

    static void RealModsLoaded(Checks t)
    {
        var run = Harness.Run(With("Fixed Farm Storage", "Storage Amount Doubled", "cubic cubes"));
        foreach (var source in new[] { Farm, Doubled, Cubic })
        {
            var sets = Of(run, source).Where(s => !Extra(s)).ToList();
            // The Foodcube icon set (D4a) is left out as provided while Cubic Cubes is loaded (that mod shows its own copy of the picture).
            var other = sets.Where(s => run.Summary.Outcomes[s.Id] != (s.ProvidedBy is null ? Outcome.AlreadyPresent : Outcome.Provided))
                .Select(s => $"{s.Id} {run.Summary.Outcomes[s.Id]}").ToList();
            t.That(sets.Count > 0 && other.Count == 0, $"{source}: its {sets.Count} sets are already present", string.Join(", ", other.Take(5)));
        }
        var extras = Of(run, Doubled).Where(Extra).ToList();
        t.That(extras.Count == 4 && extras.All(s => run.Summary.Outcomes[s.Id] == Outcome.Applied),
            "the 4 stores Storage Amount Doubled leaves alone still apply (that mod does not double them)");
        t.That(run.Problem is null, "the merge check accepts the rest");
    }

    static void OtherModSkipsOne(Checks t)
    {
        var db = Harness.BaseGame();
        var files = DataFiles.Load(Harness.ModFolder, _ => { });
        var wheat = files.Sources.Single(f => f.Source == Farm).ChangeSets.Single(s => s.Edits[0].RecordName == "farming wheat");
        var store = files.Sources.Single(f => f.Source == Doubled).ChangeSets.First(s => !Extra(s));
        Harness.OtherMod(db, Scenarios.Change(db, wheat.Edits[0].Record, r => r.References["produces"] = [new FcsReference(wheat.Edits[0].Target!, 30, 0, 0)]));
        Harness.OtherMod(db, Scenarios.Change(db, store.Edits[0].Record, r => r.Floats[Mult] = 7f));
        Harness.OtherMod(db, Scenarios.Change(db, Foodcube, r => r.Ints["inventory footprint width"] = 1));
        var run = Harness.Run(db);

        t.That(run.Summary.Outcomes[wheat.Id] == Outcome.Changed
            && run.Data.Find(wheat.Edits[0].Record)!.GetReferences("produces")[0].Values.Value0 == 30, "wheat: another mod's 30 stays, the set is skipped");
        t.That(Of(run, Farm).Where(s => s.Id != wheat.Id).All(s => run.Summary.Outcomes[s.Id] == Outcome.Applied), "the other 5 farms apply");
        t.That(run.Summary.Outcomes[store.Id] == Outcome.Changed && run.Data.Find(store.Edits[0].Record)!.GetFloat(Mult) == 7f,
            $"{store.Edits[0].RecordName}: another mod's 7 stays, the set is skipped");
        t.That(Of(run, Doubled).Where(s => s.Id != store.Id).All(s => run.Summary.Outcomes[s.Id] == Outcome.Applied), "the other 67 stores apply");
        var cube = Of(run, Cubic).Single(s => s.Edits[0].Field == "inventory footprint width");
        var cubeIcon = Of(run, Cubic).Single(s => s != cube);
        t.That(run.Summary.Outcomes[cube.Id] == Outcome.Changed && run.Data.Find(Foodcube)!.GetInt("inventory footprint width") == 1,
            "Foodcube: another mod's width 1 stays");
        t.That(run.Summary.Outcomes[cubeIcon.Id] == Outcome.NeedsSet && run.Data.Find(Foodcube)!.Filenames["icon"] == @".\data\items\icons\Foodcube.png",
            "its 2x2 icon is not set on a cube that is not 2x2 (the set it needs was skipped)");
        t.That(new[] { wheat.Id, store.Id, cube.Id }.All(id => run.Log.Any(l => l.StartsWith($"skipped {id}", StringComparison.Ordinal))), "each skip is logged");
        t.That(run.Problem is null, "the merge check accepts the rest");
    }

    static void OnForgottenBuildings(Checks t)
    {
        // The base game's multipliers; Forgotten Buildings' own values are read from its .mod at run time (below), not written here.
        var expected = new Dictionary<string, float>
        {
            ["Large Barrels"] = 100000, ["Wooden Barrel"] = 100000, ["Cannibal Storage"] = 1, ["Storage: Stones (old)"] = 100000,
        };
        var plain = Harness.Run(Harness.BaseGame());
        var sets = Of(plain, Doubled).Where(Extra).ToList();
        t.That(sets.Count == 4 && sets.All(s => s.Kind == Kinds.Balance && s.Category == "Storage amount doubled" && s.Edits.Single().BuildsOn?.Single().Mod == "Forgotten Buildings.mod"),
            "4 balance sets under Storage amount doubled, each able to build on Forgotten Buildings.mod");
        var names = sets.ToDictionary(s => s.Edits[0].RecordName.Trim(), s => s.Edits[0].Record);
        t.That(names.Keys.ToHashSet().SetEquals(expected.Keys), string.Join(", ", names.Keys));

        t.None(expected.Where(e => plain.Summary.Outcomes[sets.Single(s => s.Edits[0].Record == names[e.Key]).Id] != Outcome.Applied
            || plain.Data.Find(names[e.Key])!.GetFloat(Mult) != 2 * e.Value).Select(e => $"{e.Key}: {plain.Data.Find(names[e.Key])!.GetFloat(Mult)}").ToList(),
            "without Forgotten Buildings: each base value doubled (100000 -> 200000, Cannibal Storage 1 -> 2)");

        var fbOnly = With("Forgotten Buildings");
        var fbValues = expected.Keys.ToDictionary(k => k, k => fbOnly.Find(names[k])!.GetFloat(Mult));
        t.That(fbValues.All(v => v.Value != expected[v.Key]), "Forgotten Buildings changes each of the 4 multipliers");
        var fb = Harness.Run(With("Forgotten Buildings"));
        t.None(expected.Keys.Where(k => fb.Summary.Outcomes[sets.Single(s => s.Edits[0].Record == names[k]).Id] != Outcome.Applied
            || fb.Data.Find(names[k])!.GetFloat(Mult) != 2 * fbValues[k]).Select(k => $"{k}: {fb.Data.Find(names[k])!.GetFloat(Mult)}").ToList(),
            "with Forgotten Buildings: its value doubled");
        t.That(sets.All(s => fb.Log.Any(l => l.Contains(": built on Forgotten Buildings.mod's", StringComparison.Ordinal) && l.StartsWith(s.Edits[0].Id, StringComparison.Ordinal))),
            "each is logged as built on Forgotten Buildings.mod's value");
        var again = Harness.Run(With("Forgotten Buildings", "Storage Amount Doubled"));
        t.That(sets.All(s => again.Summary.Outcomes[s.Id] == Outcome.Applied) && again.Problem is null,
            "with both mods loaded: the 4 still apply on top of Forgotten Buildings");

        foreach (var withFb in new[] { false, true })
        {
            var db = withFb ? With("Forgotten Buildings") : Harness.BaseGame();
            Harness.OtherMod(db, Scenarios.Change(db, LargeBarrels, r => r.Floats[Mult] = 33f));
            var run = Harness.Run(db);
            var barrels = sets.Single(s => s.Edits[0].Record == LargeBarrels);
            t.That(run.Summary.Outcomes[barrels.Id] == Outcome.Changed && run.Data.Find(LargeBarrels)!.GetFloat(Mult) == 33f
                && run.Log.Any(l => l.StartsWith($"skipped {barrels.Id}", StringComparison.Ordinal)),
                $"{(withFb ? "with" : "without")} Forgotten Buildings, another mod's Large Barrels value 33: skipped, logged, 33 stays");
            t.That(sets.Where(s => s != barrels).All(s => run.Summary.Outcomes[s.Id] == Outcome.Applied), "the other 3 apply");
        }
    }

    static void Toggles(Checks t)
    {
        foreach (var (source, off, heading) in new[]
        {
            (Farm, new PatchSettings { FarmStorage = false }, new PatchSettings { FarmStorageSizes = false }),
            (Doubled, new PatchSettings { StorageDoubled = false }, new PatchSettings { StorageAmountDoubled = false }),
            (Cubic, new PatchSettings { CubicCubes = false }, new PatchSettings { FoodcubeSize = false }),
        })
        {
            foreach (var (name, settings) in new[] { ("source", off), ("heading", heading) })
            {
                var run = Harness.Run(Harness.BaseGame(), settings);
                var others = run.Files.Sources.Where(f => f.Source != source).SelectMany(f => f.ChangeSets).Count(s => run.Summary.Outcomes[s.Id] == Outcome.Off);
                t.That(Of(run, source).All(s => run.Summary.Outcomes[s.Id] == Outcome.Off) && others == 0, $"{source}: the {name} toggle off turns off its sets only");
            }
        }
        var balance = Harness.Run(Harness.BaseGame(), new PatchSettings { Balance = false });
        t.That(Of(balance, Farm).All(s => balance.Summary.Outcomes[s.Id] == Outcome.Applied)
            && Of(balance, Doubled).Concat(Of(balance, Cubic)).All(s => balance.Summary.Outcomes[s.Id] == Outcome.Off),
            "the Balance kind off: the storage doubling and the Foodcube size off, the farm fixes on");
        var fixes = Harness.Run(Harness.BaseGame(), new PatchSettings { Fixes = false });
        t.That(Of(fixes, Farm).All(s => fixes.Summary.Outcomes[s.Id] == Outcome.Off), "the Fixes kind off: the farm storage sizes off");

        var files = DataFiles.Load(Harness.ModFolder, _ => { });
        var presets = new Presets(files);
        foreach (var (preset, farm, rest) in new[] { (Presets.FixesOnly, true, false), (Presets.Balanced, true, false), (Presets.Everything, true, true) })
        {
            bool On(string key) => presets.Value(PatchSettings.Toggles.Single(x => x.Key == key), preset);
            t.That(On(nameof(PatchSettings.FarmStorageSizes)) == farm && On(nameof(PatchSettings.StorageAmountDoubled)) == rest
                && On(nameof(PatchSettings.FoodcubeSize)) == rest && On(nameof(PatchSettings.Fixes)) && On(nameof(PatchSettings.Balance)) == rest,
                $"{preset}: farm storage sizes {(farm ? "on" : "off")}, storage doubling and Foodcube size {(rest ? "on" : "off")}");
        }

        var helper = new Bisect(files).Headings(new PatchSettings());
        foreach (var (key, count) in new[] { (nameof(PatchSettings.FarmStorageSizes), 6), (nameof(PatchSettings.StorageAmountDoubled), 68), (nameof(PatchSettings.FoodcubeSize), 2) })
            t.That(helper.Find(h => h.Key == key) is { } h && h.Sets.Count == count, $"the troubleshooting helper lists {key} ({count} sets)");

        string[] loaded = ["gamedata.base", "Fixed Farm Storage.mod", "Storage Amount Doubled.mod", "cubic cubes.mod"];
        t.That(OriginalMods.Warned(loaded, new PatchSettings()).SequenceEqual(["Fixed Farm Storage.mod", "Storage Amount Doubled.mod", "cubic cubes.mod"]),
            "the warning names all three while their toggles are on");
        t.That(OriginalMods.Warned(loaded, new PatchSettings { FoodcubeSize = false, StorageDoubled = false }).SequenceEqual(["Fixed Farm Storage.mod"]),
            "no warning for Cubic Cubes with Foodcube size off, nor Storage Amount Doubled with its source off");
        t.That(OriginalMods.Warned(["gamedata.base", "Unofficial Patches for Kenshi.mod"], new PatchSettings { Upk = false }).Count == 1,
            "the three sources are still warned about whenever loaded");
        t.That(OriginalMods.Notice(OriginalMods.Warned(loaded, new PatchSettings())).Contains("cubic cubes.mod"), "the Warning row and notice name Cubic Cubes");
        t.That(!RuleEngine.OriginalsLoaded(With("Fixed Farm Storage")), "a merged storage mod does not make the race rules stand aside");
    }
}
