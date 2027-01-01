using System.Text.Json;
using KenshiPatchesAndFixesMeitou.Engine;
using KenshiPatchesAndFixesMeitou.Model;
using KenshiPatchesAndFixesMeitou.Settings;
using KenshiPatchesAndFixesMeitou.Troubleshoot;
using KenshiPatchesAndFixesMeitou.Ui;
using Meitou.Modding;

namespace EngineTests;

/// <summary>
/// The Mods page: presets and the troubleshooting helper, on the game's own settings group (built as <c>AddSettings</c> builds it, so the page's
/// checks of the attributes run). A restart is simulated as the game does one: the group's values and presets are written as
/// <c>meitou.user.json</c> keeps them (a default is not kept), read back by the data phase's reader, and a fresh page is built from them.
/// </summary>
static partial class PageScenarios
{
    #region Page

    /// <summary>
    /// The mod's id, as the settings file keys it.
    /// </summary>
    const string ModId = "KenshiPatchesAndFixesMeitou";

    /// <summary>
    /// The data files, loaded once.
    /// </summary>
    static readonly Lazy<DataFiles> Files = new(() => DataFiles.Load(Harness.ModFolder, _ => { }));

    /// <summary>
    /// One start's Mods page: the settings, their group, the preset sync and the helper, wired as <c>PatchesMod.Initialize</c> wires them.
    /// </summary>
    sealed class Page
    {
        public readonly PatchSettings Settings = new();
        public readonly ModSettingsGroup Group;
        public readonly SettingWriter Writer;
        public readonly PresetSync Presets;
        public readonly Troubleshooter Helper;
        public readonly List<string> Log = [];

        /// <summary>
        /// A page holding <paramref name="saved"/> (as the game sets kept values) and <paramref name="presets"/>, after a start whose data phase
        /// gave <paramref name="summary"/>.
        /// </summary>
        public Page(IReadOnlyDictionary<string, string>? saved = null, Dictionary<string, Dictionary<string, string>>? presets = null,
            Summary? summary = null)
        {
            Group = new ModSettingsGroup(ModId, "KenshiPatchesAndFixesMeitou.mod", Settings);
            foreach (var (key, text) in saved ?? new Dictionary<string, string>())
                Group.Settings.FirstOrDefault(s => s.Key == key)?.Restore(text);
            Group.UsePresets(presets);

            Writer = new SettingWriter(Group);
            Presets = new PresetSync(Settings, new Presets(Files.Value), Writer);
            Presets.Reconcile();
            Helper = new Troubleshooter(Group, Settings, new Bisect(Files.Value), Writer, summary, Log.Add);
            Group.Changed += Changed;
            Helper.Refresh();
        }

        /// <summary>
        /// A setting changed: the player's changes go to the preset sync and the helper, as in the mod.
        /// </summary>
        void Changed(ModSetting setting)
        {
            if (Writer.Applying) return;

            Presets.Changed(setting);
            Helper.HandChange(setting);
        }

        /// <summary>
        /// Sets a setting as the page does when the player changes it.
        /// </summary>
        public void Player(string key, object value) => Group.Settings.First(s => s.Key == key).Set(value);

        /// <summary>
        /// The values the game keeps for this page (every value setting that is not its default), as invariant text.
        /// </summary>
        public Dictionary<string, string> Kept() => Group.Settings
            .Where(s => s.Kind != ModSettingKind.Action && !s.IsDefault)
            .ToDictionary(s => s.Key, s => s.Text, StringComparer.Ordinal);

        /// <summary>
        /// Every toggle's and the preset's value.
        /// </summary>
        public Dictionary<string, string> Toggles() => Settings.Snapshot();

        /// <summary>
        /// Restarts the game: writes the kept values as <c>meitou.user.json</c>, runs the data phase's reading of them (and its troubleshooting
        /// plan), and builds the next start's page from the same file and presets. <paramref name="plan"/> is the data phase's plan, for the caller.
        /// </summary>
        public Page Restart(out PatchSettings dataPhase, out TroubleshootPlan plan)
        {
            string file = Path.Combine(Path.GetTempPath(), $"kpfm-{Environment.ProcessId}-meitou.user.json");
            var kept = Kept();
            File.WriteAllText(file, JsonSerializer.Serialize(new { modSettings = new Dictionary<string, object> { [ModId] = kept } }));
            dataPhase = SavedSettings.ReadFrom(file, ModId, Log.Add);
            File.Delete(file);

            plan = TroubleshootPlan.For(dataPhase, Files.Value, Log.Add);
            var summary = new Summary { Step = plan.Step };
            return new Page(kept, Group.PresetValues(), summary);
        }
    }

    /// <summary>
    /// The rows the page shows for <paramref name="group"/> under the mod's row, as the game builds them (<c>ModSettingsRows.AddSettingRows</c>):
    /// a setting outside a sub-group is a row; a sub-group with a visible member is a header row (its visible Header setting, else its name) and
    /// its other visible members, every sub-group open as each starts the first time it is shown. Labels, a sub-group's prefixed with "> ".
    /// </summary>
    static List<string> Rows(ModSettingsGroup group)
    {
        var rows = new List<string>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var setting in group.Settings.Where(s => s.Visible))
        {
            if (setting.SubGroup.Length == 0)
            {
                rows.Add(setting.Label);
                continue;
            }

            if (!seen.Add(setting.SubGroup)) continue;
            var members = group.Settings.Where(m => m.SubGroup == setting.SubGroup).ToList();
            var head = members.FirstOrDefault(m => m.Header && m.Visible);
            rows.Add("> " + (head?.Label ?? setting.SubGroup));
            rows.AddRange(members.Where(m => m.Visible && m != head).Select(m => "  " + m.Label));
        }
        return rows;
    }

    /// <summary>
    /// The value keys the earlier layout (0.1.0 before the page was shortened) kept in <c>meitou.user.json</c>: the preset, every toggle, the
    /// helper's state and the two read-only rows.
    /// </summary>
    static readonly string[] EarlierKeys =
    [
        "Preset", "Upk", "Shidan", "Crunk", "Meitou", "RaceRules", "Fixes", "Balance", "QualityOfLife", "CrunkAi", "CrunkAnimals", "CrunkCrafting",
        "CrunkDialogue", "CrunkEconomy", "CrunkFaction", "CrunkFood", "CrunkMisc", "CrunkNoGo", "CrunkNpcs", "CrunkOptimizations", "CrunkRaces",
        "CrunkRecruits", "ShidanNpcGear", "UpkBuildings", "UpkCharacters", "UpkClothing", "UpkEnvironment", "UpkFactions", "UpkGameplay",
        "UpkGraphical", "UpkItems", "UpkRaces", "UpkResearch", "ShidanBuildings", "ShidanCharacters", "ShidanFactions", "ShidanGameplay",
        "ShidanItems", "MeitouAi", "MeitouText", "RuleSouthHivePrinceMyRace", "RuleSouthHivePrinceTargetRace",
        "RuleDeadhivePrinceMyRace", "RuleDeadhivePrinceTargetRace", "RuleHiveQueenTargetRace", "RuleSouthHiveDrones", "TroubleshootStatus",
        "ThisStart", "TroubleshootState",
    ];

    /// <summary>
    /// The keys 0.1.0 kept that 0.2.0 removed: the character portraits' heading (decision D5a).
    /// </summary>
    static readonly string[] RemovedKeys = ["MeitouPortraits"];

    /// <summary>
    /// The keys 0.2.0 added: one source toggle per small mod and the longer mercenary contracts.
    /// </summary>
    /// <summary>
    /// 0.2.2: the small mods of kind balance (all but Fixed Farm Storage and the Splint Kits, fixes, and Let's Talk and Vanilla Armor Colors,
    /// quality of life), written out by hand so the test checks <c>SmallModKinds</c> instead of repeating it.
    /// </summary>
    static readonly string[] BalanceSmallMods =
    [
        "StrongerGates", "AntiAssassinate", "AntiSneak", "CheaperCopper", "FunCrossbows", "CubicCubes", "DrinkableWater", "EconomyFoodRebalance",
        "ShoppingEconomy", "ForgivingToughness", "GeneralBalanceFixes", "HardLaborStrength", "MilitaryCrossbowmen", "MoreSkeletons",
        "PurchasingPower", "SkeletonRepairKits", "PlateJacketsEqual", "PocketChange", "PrisonerCages", "ProfitableSlavery", "SensibleSlavers",
        "ShopsMoreItems", "UsefulShoes", "StorageDoubled", "StrongerUniqueRecruits", "TradeWhileDisguised", "TrainingDummy", "ViableHiveSoldiers",
        "WeakEnemySquads", "BackpackDistribution", "FoodForEveryone", "NobleHunterSquads", "TradeRoutes",
    ];

    static readonly string[] AddedKeys =
    [
        "GeneralBalanceFixes", "WeakEnemySquads", "ViableHiveSoldiers", "VanillaArmorColors", "MilitaryCrossbowmen", "ForgivingToughness",
        "TradeWhileDisguised", "StrongerUniqueRecruits", "StrongerGates", "SplintKits", "CheaperCopper", "SensibleSlavers", "PrisonerCages",
        "PlateJacketsEqual", "MoreSkeletons", "AntiSneak", "AntiAssassinate", "HardLaborStrength", "FunCrossbows", "DrinkableWater", "UsefulShoes",
        "ShoppingEconomy", "PurchasingPower", "EconomyFoodRebalance", "ShopsMoreItems", "PocketChange", "SkeletonRepairKits", "LetsTalk",
        "ProfitableSlavery", "LongerContracts", "NobleHunterShoes", "NobleHunterSquads", "TradeRoutes", "FoodForEveryone", "BackpackDistribution",
        "GorilloFur", "CoastZones", "LampWalls",
    ];

    #endregion

    #region Scenarios

    /// <summary>
    /// The page scenarios.
    /// </summary>
    public static readonly (string Name, Action<Checks> Run)[] All =
    [
        ("presets set the toggles; a hand change makes Custom", PresetsSetToggles),
        ("troubleshooting finds planted culprits", FindsCulprits),
        ("0.2.0: a 0.1.0 settings file with the removed MeitouPortraits key loads cleanly", RemovedKeyLoads),
        ("0.2.0: the Small mods rows and the contracts row", SmallModRows),
        ("troubleshooting restores the original settings exactly", RestoresExactly),
        ("troubleshooting: answers need a restart; repeatable; engine agrees", StepsAndEngine),
        ("page layout: short under a preset, every toggle reachable", Layout),
        ("saved settings of the earlier layout load unchanged", EarlierSettings),
        ("saved settings from before the small mods' group was renamed load unchanged", RenamedGroup),
        ("0.2.2: the small mods follow the presets by kind; Custom and earlier saved presets", SmallModsFollowPresets),
        ("0.2.3: settings files saved by 0.2.2 (each preset, Custom with the old Hard labor row on and off) load with the same preset and values", Saved022),
        ("0.2.3: a troubleshooting run saved by 0.2.2 does not break: refused as other data, Restore gives back the settings", Troubleshoot022),
    ];

    /// <summary>
    /// Each preset sets every toggle to the mapping worked out from the data (printed), Shidan's NPC gear off in Fixes only and Balanced; the sets a
    /// preset lets apply are only of its kinds; a hand change makes the preset Custom; saved toggles that match no preset are reconciled to Custom.
    /// </summary>
    static void PresetsSetToggles(Checks t)
    {
        var page = new Page();
        t.That(page.Group.Settings.Count > 40, $"the page's group builds ({page.Group.Settings.Count} rows, the game's own attribute checks pass)");
        t.That(page.Settings.Preset == Presets.Everything && PatchSettings.Toggles.All(x => page.Settings.Get(x.Key)),
            "default: Everything, every toggle on");

        string[] fixesOff = ["Balance", "QualityOfLife", "UpkGraphical", "ShidanNpcGear", "ShidanBuildings", "ShidanFactions", "ShidanItems",
            "CrunkCrafting", "CrunkEconomy", "CrunkFaction", "CrunkNoGo", "CrunkNpcs", "CrunkOptimizations", "CrunkRecruits",
            "StorageAmountDoubled", "FoodcubeSize", "TrainingDummyLevels", .. BalanceSmallMods, "LetsTalk", "VanillaArmorColors", "LongerContracts"];
        string[] balancedOff = ["Balance", "ShidanNpcGear", "ShidanBuildings", "ShidanFactions", "ShidanItems", "CrunkEconomy", "CrunkFaction",
            "CrunkNoGo", "CrunkRecruits", "StorageAmountDoubled", "FoodcubeSize", "TrainingDummyLevels", .. BalanceSmallMods];
        Preset(t, page, Presets.FixesOnly, fixesOff, [Kinds.Fix]);
        Preset(t, page, Presets.Balanced, balancedOff, [Kinds.Fix, Kinds.Qol]);
        Preset(t, page, Presets.Everything, [], [Kinds.Fix, Kinds.Qol, Kinds.Balance]);

        page.Player(nameof(PatchSettings.UpkGraphical), false);
        t.That(page.Settings.Preset == Presets.Custom && !page.Settings.UpkGraphical, "turning UPK Graphical off by hand makes the preset Custom");
        page.Player(nameof(PatchSettings.UpkGraphical), true);
        t.That(page.Settings.Preset == Presets.Custom, "turning it back on keeps Custom (the player chose the toggles)");

        var stale = new Page(new Dictionary<string, string> { ["Preset"] = Presets.Balanced, ["CrunkAi"] = "false" });
        t.That(stale.Settings.Preset == Presets.Custom, "saved toggles that match no preset load as Custom");
    }

    /// <summary>
    /// Chooses <paramref name="preset"/> and checks the toggles off are exactly <paramref name="off"/> and the sets it lets apply are of
    /// <paramref name="kinds"/> only.
    /// </summary>
    static void Preset(Checks t, Page page, string preset, string[] off, string[] kinds)
    {
        page.Player(nameof(PatchSettings.Preset), preset);
        var actualOff = PatchSettings.Toggles.Where(x => !page.Settings.Get(x.Key)).Select(x => x.Key).ToList();
        Console.WriteLine($"    {preset}: off {(actualOff.Count == 0 ? "nothing" : string.Join(", ", actualOff))}");
        t.That(page.Settings.Preset == preset && actualOff.ToHashSet().SetEquals(off), $"{preset} turns off exactly {off.Length} toggles",
            string.Join(", ", actualOff));

        var applying = Files.Value.Sources.SelectMany(f => f.ChangeSets).Where(page.Settings.Includes).ToList();
        t.That(applying.Count > 0 && applying.All(s => kinds.Contains(s.Kind)),
            $"{preset}: the {applying.Count} sets it lets apply are all {string.Join("/", kinds)}");
    }

    /// <summary>
    /// The helper narrows to a planted culprit set: the first set of the first heading, the last set of the last heading, one deep inside the
    /// largest heading, one in Shidan's NPC gear, one NPC's weapons alone (its other lists' sets are not blamed), the first and last of the NPC
    /// gear sets and one of UPK's guard AI packages (split headings); with a Balanced start and a culprit there; and finds nothing when the mod is
    /// not the cause. A culprit in a set others require (the records a split group adds) is never turned off alone: the helper ends naming its
    /// heading.
    /// </summary>
    static void FindsCulprits(Checks t)
    {
        var bisect = new Bisect(Files.Value);
        var headings = bisect.Headings(new PatchSettings());
        var characters = headings.First(h => h.Key == nameof(PatchSettings.UpkCharacters)).Sets;
        var gear = headings.First(h => h.Key == nameof(PatchSettings.ShidanNpcGear)).Sets;

        Culprit(t, "first set of the first heading", headings[0].Sets[0], null);
        Culprit(t, "last set of the last heading", headings[^1].Sets[^1], null);
        Culprit(t, "a set deep inside UPK Characters", characters[characters.Count * 2 / 3], null);
        Culprit(t, "a set in Shidan's NPC gear", gear[gear.Count / 2], null);
        var narrowed = bisect.SetsOf(new PatchSettings(), nameof(PatchSettings.ShidanNpcGear));
        var weapons = narrowed.Where(x => x.Edits.Any(e => e.List == "weapons")).ToList();
        var oneNpc = weapons[weapons.Count / 3];
        Culprit(t, $"an NPC's weapons alone ({oneNpc.Edits[0].RecordName.Trim()}, {narrowed.Count(x => x.Edits[0].Record == oneNpc.Edits[0].Record)} sets of that NPC)",
            oneNpc, null);
        Culprit(t, "the first NPC gear set the helper narrows", narrowed[0], null);
        Culprit(t, "the last NPC gear set the helper narrows", narrowed[^1], null);
        var guards = bisect.SetsOf(new PatchSettings(), nameof(PatchSettings.UpkGameplay)).Where(x => x.Requires is not null).ToList();
        Culprit(t, $"one of UPK's {guards.Count} guard AI packages", guards[guards.Count / 2], null);

        var limbs = gear.First(x => gear.Any(o => o.Requires?.Contains(x.Id) == true));
        var shared = Run(limbs, null, out _, out int sharedSteps);
        t.That(shared.Settings.State is { Outcome: TroubleshootState.FoundHeading, Heading: nameof(PatchSettings.ShidanNpcGear) },
            $"a culprit in the limbs' set (never off alone): ends naming the NPC gear heading after {sharedSteps} answers",
            shared.Settings.State?.Encode() ?? "");

        var balanced = new Page();
        balanced.Player(nameof(PatchSettings.Preset), Presets.Balanced);
        var bHeads = bisect.Headings(balanced.Settings);
        Culprit(t, "Balanced start, a set of its last heading", bHeads[^1].Sets[0], balanced.Kept());

        var outcome = Run(null, null, out _, out int steps);
        t.That(outcome.Settings.State?.Outcome == TroubleshootState.FoundNothing,
            $"no culprit in the mod: finished 'not one heading of this mod' after {steps} answers", outcome.Settings.State?.Outcome ?? "not finished");
    }

    /// <summary>
    /// Runs the helper against <paramref name="culprit"/> and checks it finds that change set within the expected number of steps.
    /// </summary>
    static void Culprit(Checks t, string what, ChangeSet culprit, Dictionary<string, string>? start)
    {
        var page = Run(culprit, start, out var original, out int steps);
        var headings = new Bisect(Files.Value).Headings(PatchSettings.From(original));
        var heading = headings.First(h => h.Sets.Contains(culprit));
        // The split is by edits, so a small unit takes more halvings than a large one: about log2 of its share of the edits, per stage, plus one
        // for each stage's rounding and the checks of a unit alone.
        int total = headings.Sum(h => h.Edits);
        int bound = Halvings(total, heading.Edits) + Halvings(heading.Edits, culprit.Edits.Count) + 4;
        bool found = page.Settings.State is { Outcome: TroubleshootState.FoundSet } s && s.Set == culprit.Id && s.Heading == heading.Key;
        t.That(found && steps <= bound, $"{what}: found {culprit.Id} in {heading.Name} after {steps} answers (at most {bound})",
            page.Settings.State?.Encode() ?? "");
        t.That(page.Settings.Shown().Contains(culprit.Id) && page.Settings.Shown().Contains(culprit.Description[..20]),
            "the status names the change set and its description");
    }

    /// <summary>
    /// Plays the helper to its end: Start, then per step a restart, the problem judged from what the data phase would apply (the culprit's set on:
    /// its toggles include it and the step does not turn it off, as <see cref="PatchEngine"/> decides), and the answer. Returns the last page.
    /// </summary>
    static Page Run(ChangeSet? culprit, Dictionary<string, string>? start, out Dictionary<string, string> original, out int answers)
    {
        var page = new Page(start);
        original = page.Toggles();
        page.Helper.Start();
        answers = 0;
        while (page.Settings.State is { Done: false } && answers < 60)
        {
            page = page.Restart(out var dataPhase, out var plan);
            // No culprit: the problem is not the mod's, so it is always there.
            bool problem = culprit is null || (dataPhase.Includes(culprit) && !plan.SetsOff.Contains(culprit.Id));
            page.Helper.Answer(gone: !problem);
            answers++;
        }
        return page;
    }

    /// <summary>
    /// Restore puts back every toggle and the preset exactly, from a Custom start: at once, mid-way after restarts (a quit or crash keeps the
    /// state in the file), when finished, and from the backup preset after the page's Restore defaults dropped the kept values.
    /// </summary>
    static void RestoresExactly(Checks t)
    {
        var start = new Page();
        start.Player(nameof(PatchSettings.Preset), Presets.Balanced);
        start.Player(nameof(PatchSettings.CrunkAi), false);
        start.Player(nameof(PatchSettings.Shidan), false);
        var original = start.Toggles();
        var kept = start.Kept();

        var page = new Page(kept);
        page.Helper.Start();
        t.That(page.Settings.State is not null && !page.Toggles().SequenceEqual(original), "Start saves the toggles and changes them for step 1");
        page.Helper.Restore();
        t.That(Same(page.Toggles(), original) && page.Settings.TroubleshootState == "" && !page.Group.Presets.Contains(Troubleshooter.Backup),
            "Restore at once: every toggle and the preset (Custom) as before; no state, no backup preset left");

        page = new Page(kept);
        page.Helper.Start();
        for (int i = 0; i < 3; i++)
        {
            page = page.Restart(out _, out _);
            page.Helper.Answer(gone: i % 2 == 0);
        }
        page = page.Restart(out _, out _);
        t.That(page.Settings.State is { Step: 4 }, "the state survives restarts in the settings file (step 4 after 3 answers)");
        page.Helper.Restore();
        t.That(Same(page.Toggles(), original), "Restore after 3 steps and a restart: exactly the original toggles and preset");

        var done = Run(Files.Value.Sources[0].ChangeSets.First(s => PatchSettings.From(original).Includes(s)), kept, out _, out _);
        done.Helper.Restore();
        t.That(Same(done.Toggles(), original), "Restore when finished: exactly the original toggles and preset");

        page = new Page(kept);
        page.Helper.Start();
        foreach (var setting in page.Group.Settings.Where(s => s.Kind != ModSettingKind.Action)) setting.Reset();
        t.That(page.Settings.State is null && page.Settings.TroubleshootRestorable, "after Restore defaults the state is gone but Restore is still offered");
        page.Helper.Restore();
        t.That(Same(page.Toggles(), original), "Restore from the backup preset: exactly the original toggles and preset");
    }

    /// <summary>
    /// An answer before the step's restart is refused and changes nothing; the same culprit gives the same steps twice; the state stays within
    /// the setting's length; and the real engine, run with a sets step's settings, switches off exactly the step's sets as the helper's.
    /// </summary>
    static void StepsAndEngine(Checks t)
    {
        var page = new Page();
        page.Helper.Start();
        string before = page.Settings.TroubleshootState;
        string refused = page.Helper.Answer(gone: true);
        t.That(page.Settings.TroubleshootState == before && refused.StartsWith("Restart the game first", StringComparison.Ordinal),
            "an answer before restarting is refused and changes nothing");
        // The state saves every toggle (0.2.0: 30 more); its longest form, every toggle off with the longest heading and set id, still fits.
        var longest = TroubleshootState.Decode(before)!;
        longest.Saved = PatchSettings.Toggles.ToDictionary(x => x.Key, _ => "false");
        longest.Saved[nameof(PatchSettings.Preset)] = Presets.FixesOnly;
        longest.Heading = PatchSettings.Toggles.Select(x => x.Key).MaxBy(k => k.Length)!;
        longest.Set = Files.Value.Sources.SelectMany(f => f.ChangeSets).Select(c => c.Id).MaxBy(id => id.Length)!;
        longest.Outcome = TroubleshootState.FoundHeading;
        int worst = longest.Encode().Length;
        t.That(before.Length < ModSetting.MaxTextLength && worst < ModSetting.MaxTextLength - 512,
            $"the saved state is {before.Length} characters, at most {worst} (the row holds {ModSetting.MaxTextLength})");

        var culprit = new Bisect(Files.Value).Headings(new PatchSettings()).First(h => h.Key == nameof(PatchSettings.UpkFactions)).Sets[7];
        t.That(Trace(culprit).SequenceEqual(Trace(culprit)), "the same culprit gives the same steps and states twice");

        Engine(t, culprit);
    }

    /// <summary>
    /// Every state the helper passes through for <paramref name="culprit"/>.
    /// </summary>
    static List<string> Trace(ChangeSet culprit)
    {
        var states = new List<string>();
        var page = new Page();
        page.Helper.Start();
        while (page.Settings.State is { Done: false } state)
        {
            states.Add(state.Encode());
            page = page.Restart(out var dataPhase, out var plan);
            page.Helper.Answer(gone: !(dataPhase.Includes(culprit) && !plan.SetsOff.Contains(culprit.Id)));
        }
        states.Add(page.Settings.TroubleshootState);
        return states;
    }

    /// <summary>
    /// Plays to the first step inside a heading, then runs the real engine with the data phase's settings: the step's sets are switched off by the
    /// helper, nothing else is, the summary notes the step, and the "This start" text counts them.
    /// </summary>
    static void Engine(Checks t, ChangeSet culprit)
    {
        var page = new Page();
        page.Helper.Start();
        PatchSettings dataPhase;
        TroubleshootPlan plan;
        do
        {
            page = page.Restart(out dataPhase, out plan);
            if (page.Settings.State is { Stage: TroubleshootState.Sets }) break;

            page.Helper.Answer(gone: !(dataPhase.Includes(culprit) && !plan.SetsOff.Contains(culprit.Id)));
        }
        while (page.Settings.State is { Done: false });

        var run = Harness.Run(Harness.BaseGame(), dataPhase);
        var byHelper = run.Summary.Outcomes.Where(o => o.Value == Outcome.OffByHelper).Select(o => o.Key).ToHashSet();
        t.That(plan.SetsOff.Count > 0 && byHelper.SetEquals(plan.SetsOff) && run.Summary.Count(Outcome.Off) == 0 && run.Summary.Step == plan.Step,
            $"engine at step {plan.Step}: the step's {plan.SetsOff.Count} sets are switched off by the helper, none by the player");
        string status = run.Summary.Status();
        Console.WriteLine($"    This start: {status}");
        t.That(status.Contains($"switched off by the troubleshooting helper {byHelper.Count}", StringComparison.Ordinal)
            && status.Contains($"troubleshooting step {plan.Step}", StringComparison.Ordinal), "the This start text counts them and names the step");
    }

    #endregion

    #region Helpers

    /// <summary>
    /// Whether two snapshots hold the same values.
    /// </summary>
    static bool Same(Dictionary<string, string> a, Dictionary<string, string> b) =>
        a.Count == b.Count && a.All(x => b.TryGetValue(x.Key, out string? v) && v == x.Value);

    /// <summary>
    /// How many halvings by weight bring <paramref name="whole"/> down to <paramref name="part"/>.
    /// </summary>
    static int Halvings(int whole, int part) => (int)Math.Ceiling(Math.Log2(Math.Max(1.0, (double)whole / Math.Max(1, part))));

    /// <summary>
    /// The page's status row.
    /// </summary>
    static string Shown(this PatchSettings settings) => settings.TroubleshootStatus;


    /// <summary>
    /// The page's rows: under Fixes only, Balanced and Everything the top four rows (the warning only while an original is loaded), one header row
    /// per source (its toggle), the longer contracts' row (0.2.0), Shidan's NPC gear and the Troubleshooting switch, 12 rows; under Custom, or with
    /// Show all toggles on, every kind and heading toggle too, 97 (0.2.2: one Small mods sub-group, its title, the 40 small mods' rows and the
    /// four 0.1.0 headings; the portraits heading gone). A source turned off hides its headings, Shidan off hides the NPC gear row; the helper's rows show while it
    /// runs even with its switch off; the In force line follows the toggles.
    /// </summary>
    static void Layout(Checks t)
    {
        var page = new Page();
        foreach (string preset in new[] { Presets.FixesOnly, Presets.Balanced, Presets.Everything, Presets.Custom })
        {
            page.Player(nameof(PatchSettings.Preset), preset);
            var rows = Rows(page.Group);
            Console.WriteLine($"    {preset}: {rows.Count} rows; {page.Settings.InForce}");
            int expected = preset == Presets.Custom ? 97 : 12;
            t.That(rows.Count == expected, $"{preset}: {expected} rows", string.Join(" | ", rows));
        }

        page.Player(nameof(PatchSettings.Preset), Presets.FixesOnly);
        var top = Rows(page.Group);
        t.That(top.Take(3).SequenceEqual(["Preset", "In force", "Show all toggles"])
            && top.Skip(3).SequenceEqual(["> Unofficial Patches for Kenshi", "> Shidan's Tweaks & Fixes", "> Crunk Tweak Compilation",
                "> This mod's own fixes", "> Race rules", "> Longer mercenary contracts", "> Walls block lamp light", "> Shidan's NPC gear", "> Troubleshooting"]),
            "under a preset: preset, In force, Show all toggles, the five sources, the contracts, the lamps, NPC gear, Troubleshooting", string.Join(" | ", top));
        t.That(page.Settings.InForce == "Fixes only: all sources but longer contracts; fixes; 26 of 40 headings on; 5 of 40 small mods on; NPC gear off.",
            "In force sums up Fixes only", page.Settings.InForce);

        page.Player(nameof(PatchSettings.ShowAllToggles), true);
        var all = Rows(page.Group).Select(r => r.Trim().TrimStart('>').Trim()).ToList();
        var labels = page.Group.Settings.Where(s => PatchSettings.Toggles.Any(x => x.Key == s.Key)).ToList();
        string[] offHeadings = ["StorageAmountDoubled", "FoodcubeSize", "TrainingDummyLevels"];
        t.That(page.Settings.Preset == Presets.FixesOnly && Rows(page.Group).Count == 94,
            "Show all toggles lists every toggle (94 rows: the headings of the three 0.1.0 balance mods Fixes only turns off are hidden, as any "
            + "source's headings are while it is off) and leaves the preset as it is");
        t.That(labels.Count == PatchSettings.Toggles.Count && labels.All(s => s.Visible != offHeadings.Contains(s.Key)),
            $"every one of the {PatchSettings.Toggles.Count} toggles is visible with Show all toggles on but those three headings",
            string.Join(", ", labels.Where(s => s.Visible == offHeadings.Contains(s.Key)).Select(s => s.Key)));

        page.Player(nameof(PatchSettings.Crunk), false);
        var noCrunk = Rows(page.Group);
        t.That(page.Settings.Preset == Presets.Custom && noCrunk.Count == 94 - 13 && noCrunk.Contains("> Crunk Tweak Compilation"),
            "Crunk off: its 13 headings are hidden, its own row stays (preset Custom)", string.Join(" | ", noCrunk));
        t.That(page.Settings.InForce == "Custom: all sources but Crunk, longer contracts; fixes; 26 of 40 headings on; 5 of 40 small mods on; NPC gear off.",
            "In force names the source turned off", page.Settings.InForce);
        page.Player(nameof(PatchSettings.Shidan), false);
        t.That(!Rows(page.Group).Contains("> Shidan's NPC gear"), "Shidan off: the NPC gear row is hidden");

        var helper = new Page();
        helper.Player(nameof(PatchSettings.Preset), Presets.Everything);
        t.That(!Rows(helper.Group).Contains("  Status"), "the helper's rows are folded behind its switch by default");
        helper.Player(nameof(PatchSettings.ShowTroubleshooting), true);
        var open = Rows(helper.Group);
        t.That(open.Count == 16 && open.Skip(12).SequenceEqual(["  Status", "  This start", "  Troubleshoot a problem", "  Show the details"]),
            "Troubleshooting on: status, this start, Start and Show (16 rows)", string.Join(" | ", open));
        t.That(helper.Settings.Preset == Presets.Everything, "the two view switches are not toggles: the preset stays Everything");
        helper.Helper.Start();
        helper.Player(nameof(PatchSettings.ShowTroubleshooting), false);
        var running = Rows(helper.Group);
        t.That(helper.Settings.State is not null && running.Contains("  Problem still there") && running.Contains("  Restore my settings"),
            "while the helper runs its rows stay shown with the switch off", string.Join(" | ", running));
    }

    /// <summary>
    /// A settings file 0.1.0 wrote, holding the removed <c>MeitouPortraits</c> key (off, as a player who turned it off kept it) among others
    /// (Custom, Crunk off, a training dummy toggle off): the data phase's reader logs nothing and gives every other value as saved; the page loads
    /// the same toggles and does not keep the removed key; every remaining 0.1.0 key is still a setting; the new keys start on.
    /// </summary>
    static void RemovedKeyLoads(Checks t)
    {
        var earlier = new Dictionary<string, string>
        {
            ["Preset"] = Presets.Custom, ["MeitouPortraits"] = "false", ["Crunk"] = "false", ["TrainingDummyLevels"] = "false", ["MeitouText"] = "true",
        };
        string file = Path.Combine(Path.GetTempPath(), $"kpfm-removed-{Environment.ProcessId}-meitou.user.json");
        File.WriteAllText(file, JsonSerializer.Serialize(new { modSettings = new Dictionary<string, object> { [ModId] = earlier } }));
        var log = new List<string>();
        var read = SavedSettings.ReadFrom(file, ModId, log.Add);
        File.Delete(file);
        t.That(log.Count == 0, "the data phase's reader logs nothing", string.Join(" | ", log));
        t.That(read.Preset == Presets.Custom && !read.Crunk && !read.TrainingDummyLevels && read.MeitouText && read.Meitou && read.MeitouAi,
            "every other saved value is read as saved");
        t.That(AddedKeys.All(read.Get), "the 38 new toggles start on");

        var page = new Page(earlier);
        t.That(page.Settings.Preset == Presets.Custom && !page.Settings.Crunk && !page.Settings.TrainingDummyLevels, "the page loads the same values");
        t.That(page.Group.Settings.All(s => !RemovedKeys.Contains(s.Key)) && !page.Kept().ContainsKey("MeitouPortraits"),
            "the page has no row for the removed key and does not keep it");
        t.None(EarlierKeys.Where(k => page.Group.Settings.All(s => s.Key != k)).ToList(), "every other 0.1.0 key is still a setting");
        var pageKeys = page.Group.Settings.Select(s => s.Key).ToHashSet();
        t.That(AddedKeys.All(pageKeys.Contains), "the page has a row for each new key");
    }

    /// <summary>
    /// 0.2.2: one "Small mods" sub-group holds the 40 small mods (the four of 0.1.0 with their heading rows under them, and the 29 of 0.2.0 and the 7 of 0.3.0), in
    /// <c>SmallModKinds</c>' order (fixes, quality of life, balance; alphabetical by label within each); listed under Custom or with Show all
    /// toggles on; the contracts row heads its own sub-group, listed always. Each 0.2.0 small mod has exactly one heading (its title) and one data
    /// file.
    /// </summary>
    static void SmallModRows(Checks t)
    {
        var page = new Page();
        var small = page.Group.Settings.Where(s => s.SubGroup == "Small mods").Select(s => s.Key).ToList();
        string[] headings = ["FarmStorageSizes", "FoodcubeSize", "StorageAmountDoubled", "TrainingDummyLevels"];
        t.That(small.Where(k => !headings.Contains(k)).SequenceEqual(SmallModKinds.Keys) && small.Count == 44,
            $"40 small mods' rows and 4 heading rows under Small mods, in SmallModKinds' order ({small.Count})", string.Join(", ", small));
        t.That(small.IndexOf("FarmStorageSizes") == small.IndexOf("FarmStorage") + 1 && small.IndexOf("FoodcubeSize") == small.IndexOf("CubicCubes") + 1
            && small.IndexOf("StorageAmountDoubled") == small.IndexOf("StorageDoubled") + 1
            && small.IndexOf("TrainingDummyLevels") == small.IndexOf("TrainingDummy") + 1, "each 0.1.0 heading row sits right under its mod's row");
        var labels = page.Group.Settings.Where(s => s.SubGroup == "Small mods" && !headings.Contains(s.Key)).Select(s => s.Label).ToList();
        var kinds = SmallModKinds.All.Select(m => m.Kind).ToList();
        bool sorted = Enumerable.Range(1, labels.Count - 1).All(i => kinds[i] != kinds[i - 1]
            || string.Compare(labels[i - 1], labels[i], StringComparison.OrdinalIgnoreCase) < 0);
        t.That(sorted && kinds.SequenceEqual(kinds.OrderBy(k => k == Kinds.Fix ? 0 : k == Kinds.Qol ? 1 : 2)),
            "fixes, then quality of life, then balance, alphabetical within each", string.Join(" | ", labels));
        t.That(page.Group.Settings.All(s => s.SubGroup != "Small mods taken in whole"), "no setting is left under \"Small mods taken in whole\"");
        var contracts = page.Group.Settings.Where(s => s.SubGroup == "Longer mercenary contracts").ToList();
        t.That(contracts.Count == 1 && contracts[0].Key == "LongerContracts", "the contracts row is its sub-group's only row");
        foreach (string preset in new[] { Presets.FixesOnly, Presets.Balanced, Presets.Everything })
        {
            page.Player(nameof(PatchSettings.Preset), preset);
            var rows = Rows(page.Group);
            t.That(!rows.Contains("> Small mods") && rows.Contains("> Longer mercenary contracts"),
                $"{preset}: the Small mods rows are listed as the headings are (hidden), the contracts row is listed");
        }
        page.Player(nameof(PatchSettings.ShowAllToggles), true);
        var all = Rows(page.Group);
        int head = all.IndexOf("> Small mods");
        int listed = all.Skip(head + 1).TakeWhile(r => r.StartsWith("  ", StringComparison.Ordinal)).Count();
        t.That(head >= 0 && listed == 44, $"Show all toggles under Everything lists the 44 Small mods rows ({listed})");
        page.Player(nameof(PatchSettings.Preset), Presets.Balanced);
        all = Rows(page.Group);
        head = all.IndexOf("> Small mods");
        listed = all.Skip(head + 1).TakeWhile(r => r.StartsWith("  ", StringComparison.Ordinal)).Count();
        t.That(head >= 0 && listed == 41, $"under Balanced the three 0.1.0 balance mods' rows are off, so their heading rows are hidden: 41 rows ({listed})");
        page.Player(nameof(PatchSettings.Preset), Presets.Custom);
        t.That(Rows(page.Group).Contains("> Small mods"), "Custom lists them too");

        var sources = Files.Value.Sources.Where(f => PatchSettings.Toggles.Any(x => x.Scope == ToggleScope.Source && x.Source == f.Source
            && AddedKeys.Contains(x.Key))).ToList();
        t.That(sources.Count == 36, $"36 data files behind the 38 rows (the zones and the lamps are code) ({sources.Count})");
        t.None(sources.Where(f => f.Source != "longercontracts" && f.ChangeSets.Select(c => c.Category).Distinct().Count() != 1).Select(f => f.Source).ToList(),
            "each small mod's sets share one heading");
    }

    /// <summary>
    /// The small mods' sub-group was renamed "Small mods taken in whole" (was "Storage and item mods"); its settings kept their keys. A file saved
    /// before the rename (Custom, its six toggles off) loads into the same toggles in the data phase and on the page, which keeps them under the
    /// same keys and lists them under the new name; the new mod's toggles start at their defaults (on).
    /// </summary>
    static void RenamedGroup(Checks t)
    {
        string[] keys = ["FarmStorage", "FarmStorageSizes", "StorageDoubled", "StorageAmountDoubled", "CubicCubes", "FoodcubeSize"];
        var earlier = keys.ToDictionary(k => k, _ => "false");
        earlier["Preset"] = Presets.Custom;
        string file = Path.Combine(Path.GetTempPath(), $"kpfm-renamed-{Environment.ProcessId}-meitou.user.json");
        File.WriteAllText(file, JsonSerializer.Serialize(new { modSettings = new Dictionary<string, object> { [ModId] = earlier } }));
        var log = new List<string>();
        var read = SavedSettings.ReadFrom(file, ModId, log.Add);
        File.Delete(file);
        t.That(keys.All(k => !read.Get(k)) && read.Preset == Presets.Custom && read.TrainingDummy && read.TrainingDummyLevels && log.Count == 0,
            "the data phase reads the six toggles off, Custom, and the training dummy toggles on");

        var page = new Page(earlier);
        t.That(keys.All(k => !page.Settings.Get(k)) && page.Settings.Preset == Presets.Custom, "the page loads them off, still Custom");
        var group = page.Group.Settings.Where(s => keys.Contains(s.Key) || s.Key is "TrainingDummy" or "TrainingDummyLevels").ToList();
        t.That(group.Count == 8 && group.All(s => s.SubGroup == "Small mods"), "all eight sit in the merged Small mods sub-group (0.2.2)");
        t.That(page.Group.Settings.All(s => s.SubGroup != "Storage and item mods"), "no setting is left under the old name");
        var kept = page.Kept().Keys.Where(k => k is not "InForce" and not "TroubleshootStatus" and not "ThisStart").ToHashSet();
        t.That(kept.SetEquals([.. keys, "Preset"]), "the page keeps the same keys for them", string.Join(", ", kept));
        var rows = Rows(page.Group);
        int head = rows.IndexOf("> Small mods");
        t.That(head >= 0 && rows.Skip(head + 1).TakeWhile(r => r.StartsWith("  ", StringComparison.Ordinal)).Count() == 41,
            "under Custom the merged sub-group lists the 40 small mods' rows and the training dummy heading, the heading rows of the sources turned "
            + "off hidden: 41 rows", string.Join(" | ", rows.Skip(Math.Max(head, 0)).Take(8)));
    }

    /// <summary>
    /// The earlier layout's settings load into the same toggles: every key it kept is still a setting of the same type; a file it wrote (preset
    /// Custom with three toggles off, the helper's state, the read-only rows' texts) gives the same values to the data phase's reader and to the
    /// page, and the page keeps them under the same keys; one per preset loads as that preset. The new rows start at their defaults (lists
    /// folded) and their saved values round-trip through a restart without touching a toggle.
    /// </summary>
    static void EarlierSettings(Checks t)
    {
        var page = new Page();
        var missing = EarlierKeys.Where(k => page.Group.Settings.All(s => s.Key != k)).ToList();
        t.None(missing, "every key the earlier layout kept is still a setting");
        var bools = page.Group.Settings.Where(s => s.Kind == ModSettingKind.Switch).Select(s => s.Key).ToHashSet();
        t.That(PatchSettings.Toggles.All(x => bools.Contains(x.Key)), "every toggle is still a switch");

        var earlier = new Dictionary<string, string>
        {
            ["Preset"] = Presets.Custom, ["Crunk"] = "false", ["UpkGraphical"] = "false", ["ShidanNpcGear"] = "false",
            ["TroubleshootStatus"] = "Not running. Press Start to find which part of this mod causes a problem.", ["ThisStart"] = "2,000 change sets applied",
        };
        string file = Path.Combine(Path.GetTempPath(), $"kpfm-earlier-{Environment.ProcessId}-meitou.user.json");
        File.WriteAllText(file, JsonSerializer.Serialize(new { modSettings = new Dictionary<string, object> { [ModId] = earlier } }));
        var read = SavedSettings.ReadFrom(file, ModId, page.Log.Add);
        File.Delete(file);
        var expected = PatchSettings.From(earlier).Snapshot();
        t.That(read.Snapshot().OrderBy(x => x.Key).SequenceEqual(expected.OrderBy(x => x.Key)) && !read.Crunk && !read.UpkGraphical && !read.ShidanNpcGear
            && read.Preset == Presets.Custom, "the data phase reads an earlier file into the same toggles");

        var loaded = new Page(earlier);
        t.That(loaded.Toggles().OrderBy(x => x.Key).SequenceEqual(expected.OrderBy(x => x.Key)), "the page loads it into the same toggles");
        var kept = loaded.Kept();
        t.That(kept.Keys.Where(k => k is not "InForce" and not "TroubleshootStatus" and not "ThisStart").ToHashSet()
                .SetEquals(["Preset", "Crunk", "UpkGraphical", "ShidanNpcGear"]),
            "and keeps the same keys for them (no new key but the read-only lines)", string.Join(", ", kept.Keys));
        t.That(!loaded.Settings.ShowAllToggles && !loaded.Settings.ShowTroubleshooting && loaded.Settings.Detail,
            "the new switches start off; Custom lists the toggles anyway");

        var presets = new Presets(Files.Value);
        foreach (string preset in new[] { Presets.FixesOnly, Presets.Balanced })
        {
            var values = PatchSettings.Toggles.Where(x => !presets.Value(x, preset)).ToDictionary(x => x.Key, _ => "false");
            values["Preset"] = preset;
            var p = new Page(values);
            t.That(p.Settings.Preset == preset && presets.Matches(p.Settings, preset), $"an earlier file saved under {preset} loads as {preset}");
        }

        var viewed = new Page();
        viewed.Player(nameof(PatchSettings.ShowAllToggles), true);
        viewed.Player(nameof(PatchSettings.ShowTroubleshooting), true);
        var before = viewed.Toggles();
        var next = viewed.Restart(out var dataPhase, out _);
        t.That(next.Settings.ShowAllToggles && next.Settings.ShowTroubleshooting && next.Toggles().OrderBy(x => x.Key).SequenceEqual(before.OrderBy(x => x.Key))
            && dataPhase.Snapshot().OrderBy(x => x.Key).SequenceEqual(before.OrderBy(x => x.Key)) && next.Settings.Preset == Presets.Everything,
            "the view switches survive a restart and change no toggle; the preset stays Everything");

        var typed = new Page();
        typed.Player(nameof(PatchSettings.InForce), "typed over");
        typed.Player(nameof(PatchSettings.Warning), "typed over");
        t.That(typed.Settings.InForce.StartsWith("Everything:", StringComparison.Ordinal) && typed.Settings.Warning == ""
            && typed.Settings.Preset == Presets.Everything, "the read-only lines ignore what is typed into them");
    }


    /// <summary>
    /// 0.2.2: each small mod's sets carry its <c>SmallModKinds</c> kind once loaded (four differ from their data file); every preset turns a small
    /// mod's row on exactly when it keeps that kind, so Balanced has no balance row on and Fixes only only fix rows; the sets each preset lets apply
    /// are only of its kinds; a saved Custom setup loads and stays exactly as saved; a preset saved by 0.2.1 (every source row on) is set to the new
    /// values and stays that preset, with the same sets applying before and after.
    /// </summary>
    static void SmallModsFollowPresets(Checks t)
    {
        var files = Files.Value;
        t.That(SmallModKinds.All.Length == 40 && SmallModKinds.All.Select(m => m.Source).Distinct().Count() == 40, "40 small mods have a kind");
        foreach (var (key, source, kind) in SmallModKinds.All)
        {
            // The zones are code (src/Zones), with no change sets.
            if (source == "coastzones") continue;

            var file = files.Sources.SingleOrDefault(f => f.Source == source);
            t.That(file is not null && file.ChangeSets.Count > 0 && file.ChangeSets.All(c => c.Kind == kind)
                && PatchSettings.SourceKey(source) == key, $"{key} ({source}): every set is {kind}");
        }
        var raw = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (string path in Directory.GetFiles(Path.Combine(Harness.ModFolder, "data"), "*.json"))
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(path));
            string source = doc.RootElement.GetProperty("source").GetString()!;
            var setKinds = doc.RootElement.GetProperty("changeSets").EnumerateArray().Select(c => c.GetProperty("kind").GetString()!).Distinct().ToList();
            if (setKinds.Count == 1) raw[source] = setKinds[0];
        }
        var differ = SmallModKinds.All.Where(m => m.Source != "coastzones" && raw.GetValueOrDefault(m.Source) != m.Kind).Select(m => m.Source).Order(StringComparer.Ordinal).ToList();
        t.That(differ.SequenceEqual(["antiassassinate", "drinkablewater", "prisonercages", "tradedisguised"]),
            "exactly four small mods take another kind than their data file says (now balance)", string.Join(", ", differ));

        var presets = new Presets(files);
        foreach (string preset in new[] { Presets.FixesOnly, Presets.Balanced, Presets.Everything })
        {
            var wrong = SmallModKinds.All.Where(m => presets.Value(PatchSettings.Toggles.Single(x => x.Key == m.Key), preset)
                != (m.Kind == Kinds.Fix || (m.Kind == Kinds.Qol && preset != Presets.FixesOnly) || preset == Presets.Everything)).Select(m => m.Key).ToList();
            t.None(wrong, $"{preset}: each small mod's row is on exactly when the preset keeps its kind");
            var page = new Page();
            page.Player(nameof(PatchSettings.Preset), preset);
            var balanceRows = PatchSettings.Toggles.Where(x => x.Scope != ToggleScope.Kind && page.Settings.Get(x.Key)
                && files.Sources.SelectMany(f => f.ChangeSets).Where(c => Switches(x, c)).Select(c => c.Kind).Distinct().ToList() is [Kinds.Balance])
                .Select(x => x.Key).ToList();
            if (preset != Presets.Everything) t.None(balanceRows, $"{preset}: no row whose sets are all balance is on");
        }

        var custom = new Dictionary<string, string>
        {
            ["Preset"] = Presets.Custom, ["Balance"] = "false", ["GeneralBalanceFixes"] = "true", ["LetsTalk"] = "false", ["SplintKits"] = "false",
            ["StorageDoubled"] = "true", ["PocketChange"] = "false",
        };
        var saved = new Page(custom);
        var expected = PatchSettings.From(custom).Snapshot();
        t.That(saved.Settings.Preset == Presets.Custom && saved.Toggles().OrderBy(x => x.Key).SequenceEqual(expected.OrderBy(x => x.Key))
            && saved.Kept().Keys.Where(k => k is not "InForce" and not "TroubleshootStatus" and not "ThisStart").ToHashSet()
                .SetEquals(custom.Where(x => x.Value != "true").Select(x => x.Key)),
            "a saved Custom setup loads exactly as saved, and the page keeps only its own values that differ from the defaults",
            string.Join(", ", saved.Kept().Keys));
        var restarted = saved.Restart(out var dataPhase, out _);
        t.That(restarted.Settings.Preset == Presets.Custom && dataPhase.Snapshot().OrderBy(x => x.Key).SequenceEqual(expected.OrderBy(x => x.Key)),
            "and is still exactly as saved after a restart");

        foreach (string preset in new[] { Presets.FixesOnly, Presets.Balanced })
        {
            var earlier = PatchSettings.Toggles.Where(x => x.Scope != ToggleScope.Source && !presets.Value(x, preset)).ToDictionary(x => x.Key, _ => "false");
            earlier["Preset"] = preset;
            var before = PatchSettings.From(earlier);
            var page = new Page(earlier);
            t.That(page.Settings.Preset == preset && presets.Matches(page.Settings, preset),
                $"a {preset} saved by 0.2.1 (every source row on) loads as {preset}, its rows set to the 0.2.2 values");
            var sets = files.Sources.SelectMany(f => f.ChangeSets).ToList();
            t.That(sets.Where(before.Includes).Select(c => c.Id).SequenceEqual(sets.Where(page.Settings.Includes).Select(c => c.Id)),
                $"{preset}: the same {sets.Count(before.Includes)} sets apply before and after");
        }
    }

    /// <summary>
    /// Whether toggle <paramref name="toggle"/> switches <paramref name="set"/> (its source's or its heading's toggle).
    /// </summary>
    static bool Switches(Toggle toggle, ChangeSet set) =>
        toggle.Source == set.Source && (toggle.Scope == ToggleScope.Source || toggle.Name == set.Category);

    #endregion
}
