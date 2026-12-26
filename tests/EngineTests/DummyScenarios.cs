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
/// Training Dummy (Attack Stat) Tweak's records (data/trainingdummy.json): the three melee training dummies' skill caps at this mod's tier caps
/// (15 / 25 / 35, not the mod's own; its values are read from its .mod at run time), and this mod's own sets giving the other training buildings the same caps by tier (labelled
/// other-trainers).
/// </summary>
static class DummyScenarios
{
    const string Dummy = "trainingdummy";
    const string Mod = "Training_Dummy_Tweak_@Kotegiri";
    const string Rate = "output rate";
    const string MkII = "1893-gamedata.base";

    public static readonly (string Name, Action<Checks> Run)[] All =
    [
        ("Training Dummy Tweak: the mod's 3 records at this mod's caps 15 / 25 / 35", Matches),
        ("Training Dummy Tweak loaded: a set equal to the mod's value already present, the others skipped, its values stay", RealModLoaded),
        ("Training Dummy Tweak: another mod changing one dummy skips only that set", OtherModSkipsOne),
        ("Training Dummy Tweak: toggles, presets, helper, warning", Toggles),
        ("the other training buildings: the same caps by tier, applied with or without the mod", OtherTrainers),
        ("the other training buildings: another mod's cap skips only that set", OtherTrainerChanged),
    ];

    /// <summary>
    /// The other training buildings by record: name, skill, tier and the base game's cap.
    /// </summary>
    static readonly Dictionary<string, (string Name, string Skill, int Tier, float Base)> Others = new(StringComparer.Ordinal)
    {
        ["2727-gamedata.base"] = ("Locksmith Training Box", "Lockpicking", 1, 11), ["2730-gamedata.base"] = ("Locksmith Training Box II", "Lockpicking", 2, 21),
        ["97503-rebirth.mod"] = ("Locksmith Training Box III", "Lockpicking", 3, 31), ["97498-rebirth.mod"] = ("Thief Training Boxes", "Thieving", 1, 11),
        ["97500-rebirth.mod"] = ("Thief Training Boxes II", "Thieving", 2, 21), ["97501-rebirth.mod"] = ("Thief Training Boxes III", "Thieving", 3, 31),
        ["2999-gamedata.base"] = ("Training Turret", "Turrets", 1, 11), ["3003-gamedata.base"] = ("Training Turret MkII", "Turrets", 2, 21),
        ["3004-gamedata.base"] = ("Training Turret MkIII", "Turrets", 3, 31), ["43868-rebirth.mod"] = ("Assassination Dummy", "Assassination", 1, 10),
        ["43872-rebirth.mod"] = ("Assassination Dummy II", "Assassination", 2, 20), ["43873-rebirth.mod"] = ("Assassination Dummy III", "Assassination", 3, 30),
    };

    /// <summary>
    /// The caps by tier: stored 15 / 25 / 35 (Max Skill Level 14 / 24 / 34).
    /// </summary>
    static readonly float[] Caps = [15, 25, 35];

    /// <summary>
    /// The melee dummies by record: tier and the base game's cap. The original mod's values are read from its .mod (<see cref="ModCaps"/>).
    /// </summary>
    static readonly Dictionary<string, (int Tier, float Base)> Melee = new(StringComparer.Ordinal)
    {
        ["898-gamedata.base"] = (1, 6), ["1893-gamedata.base"] = (2, 11), ["1896-gamedata.base"] = (3, 16),
    };

    /// <summary>
    /// The original mod's cap for each melee dummy, read from its .mod in the Workshop folder (skips the scenario when it is not installed).
    /// </summary>
    static Dictionary<string, float> ModCaps() =>
        File().Records.Where(r => r.Floats.ContainsKey(Rate)).ToDictionary(r => r.StringId, r => r.Floats[Rate], StringComparer.Ordinal);

    static IEnumerable<ChangeSet> AllSets(RunResult run) => run.Files.Sources.Where(f => f.Source == Dummy).SelectMany(f => f.ChangeSets);

    static bool Extra(ChangeSet s) => s.Id.EndsWith("/other-trainers", StringComparison.Ordinal);

    static IEnumerable<ChangeSet> Of(RunResult run) => AllSets(run).Where(s => !Extra(s));

    static IEnumerable<ChangeSet> ExtraOf(RunResult run) => AllSets(run).Where(Extra);

    static FcsFile File() => FcsReader.ReadFile(LoadOrder.FindMods(GameInstall.Locate()!).TryGetValue(Mod, out var p) ? p : throw new MissingModException(Mod));

    static GameDatabase WithMod()
    {
        var db = Harness.BaseGame();
        MeitouScenarios.LoadStandalone(db, Mod);
        return db;
    }

    static void Matches(Checks t)
    {
        var file = File();
        var run = Harness.Run(Harness.BaseGame());
        var reference = WithMod();
        var sets = Of(run).ToList();
        t.That(sets.Count == 3 && sets.All(s => s.Kind == Kinds.Balance && s.Category == "Training dummy levels" && s.Edits.Count == 1
            && s.Edits[0].Field == Rate && run.Summary.Outcomes[s.Id] == Outcome.Applied),
            $"3 balance sets of one output rate edit under Training dummy levels, all applied on the base game ({sets.Count})");
        var wrong = new List<string>();
        var records = file.Records.Where(r => r.Floats.ContainsKey(Rate)).ToList();
        foreach (var record in records)
        {
            var (tier, baseCap) = Melee[record.StringId];
            float value = record.Floats[Rate], mine = run.Data.Find(record.StringId)!.GetFloat(Rate), theirs = reference.Find(record.StringId)!.GetFloat(Rate);
            var set = sets.Single(s => s.Edits[0].Record == record.StringId);
            if (value <= baseCap || theirs != value || mine != Caps[tier - 1] || set.Edits[0].Expected.Value!.Value.GetSingle() != baseCap
                || !set.Description.Contains($"which sets {value.ToString(System.Globalization.CultureInfo.InvariantCulture)}", StringComparison.Ordinal))
                wrong.Add($"{record.Name}: ours {mine}, the mod's {value}, merged {theirs}");
        }
        t.That(records.Count == 3 && sets.Select(s => s.Edits[0].Record).ToHashSet().SetEquals(records.Select(r => r.StringId)),
            "the 3 sets edit exactly the mod's 3 records and field");
        t.None(wrong, "MkI 6 -> 15, MkII 11 -> 25, MkIII 16 -> 35; the mod's file raises each base cap, the game merged with it holds the "
            + "file's values, and each set's description names the mod's value");
        t.That(sets.All(s => s.Description.Contains("come from Training Dummy (Attack Stat) Tweak", StringComparison.Ordinal)),
            "each set records that it comes from the mod's records");
        t.That(Melee.Values.All(m => Caps[m.Tier - 1] > m.Base), "no melee cap is lowered");
        t.That(sets.All(s => run.Data.Find(s.Edits[0].Record)!.Name == Harness.BaseGame().Find(s.Edits[0].Record)!.Name),
            "the dummies keep the game's names (the mod's \"mkI\" spelling is not a rename)");
        t.That(run.Problem is null, "the merge check accepts it");
    }

    static void RealModLoaded(Checks t)
    {
        var theirs = ModCaps();
        var run = Harness.Run(WithMod());
        var sets = Of(run).ToDictionary(s => s.Edits[0].Record);
        t.That(sets.Count == 3 && theirs.Count == 3, "3 sets on the mod's 3 records");
        foreach (var (id, (tier, _)) in Melee)
        {
            float keep = theirs[id];
            if (keep == Caps[tier - 1])
                t.That(run.Summary.Outcomes[sets[id].Id] == Outcome.AlreadyPresent && run.Data.Find(id)!.GetFloat(Rate) == keep,
                    $"{sets[id].Edits[0].RecordName}: the mod's value is this mod's too, already present");
            else
                t.That(run.Summary.Outcomes[sets[id].Id] == Outcome.Changed && run.Data.Find(id)!.GetFloat(Rate) == keep
                    && run.Log.Any(l => l.StartsWith($"skipped {sets[id].Id}", StringComparison.Ordinal)),
                    $"{sets[id].Edits[0].RecordName}: skipped as changed by another mod, logged, the mod's own value stays");
        }
        t.That(run.Problem is null, "the merge check accepts the rest");
    }

    static void OtherModSkipsOne(Checks t)
    {
        var db = Harness.BaseGame();
        Harness.OtherMod(db, Scenarios.Change(db, MkII, r => r.Floats[Rate] = 20f));
        var run = Harness.Run(db);
        var mk2 = Of(run).Single(s => s.Edits[0].Record == MkII);
        t.That(run.Summary.Outcomes[mk2.Id] == Outcome.Changed && run.Data.Find(MkII)!.GetFloat(Rate) == 20f
            && run.Log.Any(l => l.StartsWith($"skipped {mk2.Id}", StringComparison.Ordinal)), "MkII: another mod's 20 stays, the set is skipped and logged");
        t.That(Of(run).Where(s => s != mk2).All(s => run.Summary.Outcomes[s.Id] == Outcome.Applied), "MkI and MkIII apply");
        t.That(run.Problem is null, "the merge check accepts the rest");
    }

    static void Toggles(Checks t)
    {
        foreach (var (name, settings) in new[] { ("source", new PatchSettings { TrainingDummy = false }), ("heading", new PatchSettings { TrainingDummyLevels = false }) })
        {
            var run = Harness.Run(Harness.BaseGame(), settings);
            var others = run.Files.Sources.Where(f => f.Source != Dummy).SelectMany(f => f.ChangeSets).Count(s => run.Summary.Outcomes[s.Id] == Outcome.Off);
            t.That(AllSets(run).Count() == 15 && AllSets(run).All(s => run.Summary.Outcomes[s.Id] == Outcome.Off) && others == 0
                && Others.All(o => run.Data.Find(o.Key)!.GetFloat(Rate) == o.Value.Base),
                $"the {name} toggle off turns off its 15 sets (the other trainers' too, base caps kept) and nothing else");
        }
        var balance = Harness.Run(Harness.BaseGame(), new PatchSettings { Balance = false });
        t.That(AllSets(balance).All(s => balance.Summary.Outcomes[s.Id] == Outcome.Off), "the Balance kind off turns all 15 off");

        var files = DataFiles.Load(Harness.ModFolder, _ => { });
        var presets = new Presets(files);
        foreach (var (preset, on) in new[] { (Presets.FixesOnly, false), (Presets.Balanced, false), (Presets.Everything, true) })
            t.That(presets.Value(PatchSettings.Toggles.Single(x => x.Key == nameof(PatchSettings.TrainingDummyLevels)), preset) == on,
                $"{preset}: training dummy levels {(on ? "on" : "off")}");

        var helper = new Bisect(files).Headings(new PatchSettings());
        t.That(helper.Find(h => h.Key == nameof(PatchSettings.TrainingDummyLevels)) is { Sets.Count: 15 }, "the troubleshooting helper lists the heading (15 sets)");

        string[] loaded = ["gamedata.base", Mod + ".mod"];
        string notice = OriginalMods.Notice(OriginalMods.Warned(loaded, new PatchSettings()));
        t.That(OriginalMods.Warned(loaded, new PatchSettings()).SequenceEqual([Mod + ".mod"]) && notice.Contains(Mod + ".mod")
            && notice.Contains("differ") && notice.Contains("that mod's caps") && notice.Contains("25 / 35") && OriginalMods.Warning(Mod + ".mod").Contains("25 / 35"),
            "the warning names it while its toggles are on and says its caps differ (that mod's with it, 25 / 35 without)", notice);
        string[] all = ["Unofficial Patches for Kenshi.mod", "Shidan's Tweaks & Fixes.mod", "CrunkTweakCompilation.mod", "Fixed Farm Storage.mod",
            "Storage Amount Doubled.mod", "cubic cubes.mod", Mod + ".mod"];
        int longest = OriginalMods.Notice(OriginalMods.Warned(all, new PatchSettings())).Length;
        t.That(longest <= 1024, $"with every merged mod and source enabled the Warning row's text fits its 1,024 characters ({longest})");
        t.That(!OriginalMods.Notice(OriginalMods.Warned(["Fixed Farm Storage.mod"], new PatchSettings())).Contains("differ"),
            "the other merged mods' warning is unchanged");
        t.That(OriginalMods.Warned(loaded, new PatchSettings { TrainingDummyLevels = false }).Count == 0
            && OriginalMods.Warned(loaded, new PatchSettings { TrainingDummy = false }).Count == 0, "no warning with its heading or source off");
        t.That(new PatchSettings { TrainingDummy = false }.Summary().Contains("32 of 33 small mods on"),
            "the In force line counts it off among the small mods (0.2.2: counted, no longer named)");
    }

    static void OtherTrainers(Checks t)
    {
        foreach (var (name, db) in new[] { ("base game", Harness.BaseGame()), ("the mod loaded", WithMod()) })
        {
            var run = Harness.Run(db);
            var sets = ExtraOf(run).ToList();
            t.That(sets.Count == 12 && sets.All(s => s.Kind == Kinds.Balance && s.Category == "Training dummy levels" && s.Edits.Count == 1
                && s.Edits[0].Field == Rate && run.Summary.Outcomes[s.Id] == Outcome.Applied && Others.ContainsKey(s.Edits[0].Record)),
                $"{name}: the 12 other-trainers sets (balance, same heading) all apply", string.Join(", ", sets.Where(s => run.Summary.Outcomes[s.Id] != Outcome.Applied).Select(s => s.Id)));
            var wrong = Others.Where(o => run.Data.Find(o.Key)!.GetFloat(Rate) != Caps[o.Value.Tier - 1] || sets.Single(s => s.Edits[0].Record == o.Key).Edits[0].Expected.Value!.Value.GetSingle() != o.Value.Base)
                .Select(o => $"{o.Value.Name} {run.Data.Find(o.Key)!.GetFloat(Rate)}").ToList();
            t.None(wrong, $"{name}: tier I 15, II 25, III 35, each set expecting the base game's cap");
            var mod = Of(run).Select(s => run.Summary.Outcomes[s.Id]).ToList();
            t.That(name == "base game" ? mod.Count == 3 && mod.All(o => o == Outcome.Applied)
                    : mod.Count(o => o == Outcome.AlreadyPresent) == 1 && mod.Count(o => o == Outcome.Changed) == 2,
                $"{name}: the mod's 3 sets {(name == "base game" ? "apply" : "are 1 already present, 2 skipped")}");
            t.That(run.Problem is null, $"{name}: the merge check accepts it");
        }
        t.That(Others.Values.All(o => Caps[o.Tier - 1] > o.Base), "no cap is lowered (25 and 35 are above every tier II and III base cap)");
        var files = DataFiles.Load(Harness.ModFolder, _ => { });
        t.That(files.Sources.Single(f => f.Source == Dummy).ChangeSets.Where(Extra).All(s => s.Description.Contains("Not in Training Dummy (Attack Stat) Tweak", StringComparison.Ordinal)),
            "each extra set says it is this mod's own, not the original mod's");
        string[] loaded = ["gamedata.base"];
        t.That(OriginalMods.Warned(loaded, new PatchSettings()).Count == 0, "with the original mod not loaded no warning, though the extra sets apply");
    }

    static void OtherTrainerChanged(Checks t)
    {
        const string Box2 = "2730-gamedata.base";
        var db = Harness.BaseGame();
        Harness.OtherMod(db, Scenarios.Change(db, Box2, r => r.Floats[Rate] = 27f));
        var run = Harness.Run(db);
        var box = ExtraOf(run).Single(s => s.Edits[0].Record == Box2);
        t.That(run.Summary.Outcomes[box.Id] == Outcome.Changed && run.Data.Find(Box2)!.GetFloat(Rate) == 27f
            && run.Log.Any(l => l.StartsWith($"skipped {box.Id}", StringComparison.Ordinal)), "Locksmith Training Box II: another mod's 27 stays, the set is skipped and logged");
        t.That(AllSets(run).Where(s => s != box).All(s => run.Summary.Outcomes[s.Id] == Outcome.Applied), "the other 14 sets apply");
        t.That(run.Problem is null, "the merge check accepts the rest");
    }
}
