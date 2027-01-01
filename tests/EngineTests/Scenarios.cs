using KenshiPatchesAndFixesMeitou.Engine;
using KenshiPatchesAndFixesMeitou.Model;
using KenshiPatchesAndFixesMeitou.Settings;
using KenshiPatchesAndFixesMeitou.Troubleshoot;
using KenshiPatchesAndFixesMeitou.Ui;
using Meitou.Data;
using Meitou.Data.Fcs;

namespace EngineTests;

/// <summary>
/// The test scenarios, each on freshly loaded base game data.
/// </summary>
static class Scenarios
{
    #region Ids

    /// <summary>
    /// Garru's hunger rate (Crunk, Animals, one edit).
    /// </summary>
    const string Garru = "3998-gamedata.base";

    /// <summary>
    /// The Animal Feeder (Crunk, Food, a set of 15 edits on one record).
    /// </summary>
    const string Feeder = "64596-rebirth.mod";

    /// <summary>
    /// The Robotics AI task Crunk adds (from AIFixes), joined with the characters that use it.
    /// </summary>
    const string RoboticsTask = "10-AIFixes.mod";

    /// <summary>
    /// The Southern Hive King, the Skin Bandits, the Skeleton Legion and Bandits, and Samurai Armour (one of the base armours Shidan dyes).
    /// </summary>
    const string King = "96147-__Southern hive.mod";
    const string SkinBandits = "63028-Dialogue.mod";
    const string SkeletonLegion = "57737-rebirth.mod";
    const string SkeletonBandits = "62792-rebirth.mod";

    /// <summary>
    /// Conflict keys: the Southern Hive King's inventory width (J), the Skin Bandits' relation to the Skeleton Legion (I), the food raid's
    /// looting goal (G).
    /// </summary>
    const string KingKey = "96147-__Southern hive.mod|field|int:inventory w";
    const string SkinKey = "63028-Dialogue.mod|ref|relations|57737-rebirth.mod";
    const string RaidKey = "1532480-rebirth.mod|ref|Leader AI Goals|2590-gamedata.base";

    /// <summary>
    /// The original mods, in the load order their authors give (Crunk after the Unofficial Patches), with their source keys.
    /// </summary>
    internal static readonly (string Source, string Folder, string File)[] Originals =
    [
        ("upk", "Unofficial Patches for Kenshi", "Unofficial Patches for Kenshi.mod"),
        ("shidan", "Shidan's Tweaks & Fixes", "Shidan's Tweaks & Fixes.mod"),
        ("crunk", "CrunkTweakCompilation", "CrunkTweakCompilation.mod"),
    ];

    /// <summary>
    /// Every scenario by name.
    /// </summary>
    public static readonly (string Name, Action<Checks> Run)[] All =
    [
        ("base game: every set applies, the decided conflicts as decided", BaseGame),
        ("the 18 decisions take effect", DecisionsTakeEffect),
        ("left out: files only a source's folder holds, coloured clothes, Slopeless", LeftOutParts),
        ("left out by user decision: Corpse Flies range, Swamp Turtle weapon", LeftOutByUser),
        ("another mod changed a value: the whole set is skipped", ChangedByOtherMod),
        ("added record already exists: the set is skipped", AddedRecordExists),
        ("decisions: a source, another source, vanilla, skip, nonsense", DecisionsWork),
        ("toggles: every source, kind and heading", Toggles),
        ("Shidan's NPC gear toggle", NpcGear),
        ("Shidan's NPC gear split per NPC and list: structure and grouping", SplitGear),
        ("Shidan's NPC gear: one clashing list skips only its own set", SplitGearClash),
        ("Shidan's NPC gear: the limbs' set failing skips only the robot limbs sets", SplitGearLimbsFail),
        ("UPK's guard AI split per record", SplitGuards),
        ("originals loaded: nothing applied twice", OriginalsLoaded),
        ("saved settings are read from meitou.user.json", SettingsFile),
        ("two runs give the same changes", Repeatable),
    ];

    #endregion

    #region Scenarios

    /// <summary>
    /// On the base game, with the shipped decisions, every set's expected values hold: each set applies (or finds an earlier source's identical
    /// change already there) and merges to its new values; a set holding a conflict without a decision is skipped and keeps the base values.
    /// </summary>
    static void BaseGame(Checks t)
    {
        var run = Harness.Run(Harness.BaseGame());
        var sets = AllSets(run).ToList();
        int total = run.Summary.Outcomes.Count;
        var open = run.Files.Conflicts.Conflicts.Where(c => c.Decision.Trim().Length == 0).Select(c => c.Key).ToHashSet();
        int undecided = sets.Count(s => s.Edits.Any(e => open.Contains(EditKeys.Of(e))));
        int givenAway = sets.SelectMany(s => s.Edits.Select(e => (s.Source, e))).Count(x => GivenAway(run, x.Source, x.e));
        int decidedAway = sets.Count(s => s.Edits.All(e => GivenAway(run, s.Source, e)));
        foreach (string line in run.Log.Where(l => !l.StartsWith("skipped", StringComparison.Ordinal))) Console.WriteLine("    log: " + line);

        t.That(run.Problem is null, "the merge check accepts every queued change", run.Problem ?? "");
        t.That(total == sets.Count && run.Files.Sources.Select(f => f.Source).SequenceEqual([.. DataFiles.SourceOrder, "rules"]),
            $"{total} change sets loaded, in the order upk, shidan, crunk, this mod's own (meitou), the storage and Foodcube mods, the 29 small mods, "
            + "the longer contracts, then the race rules");
        t.That(run.Summary.Count(Outcome.Undecided) == undecided, $"{undecided} sets skipped for undecided conflicts");
        t.That(run.Summary.Count(Outcome.DecidedAway) == decidedAway, $"{decidedAway} sets left out whole by decisions");
        int replaced = run.Summary.Count(Outcome.Replaced);
        t.That(run.Summary.Count(Outcome.Applied) + run.Summary.Count(Outcome.AlreadyPresent) + replaced == total - undecided - decidedAway,
            $"every other set applied ({run.Summary.Count(Outcome.Applied)}), already present ({run.Summary.Count(Outcome.AlreadyPresent)}) or made "
            + $"by the race rules instead ({replaced})");
        t.That(run.Summary.LeftOutByDecision.Count == givenAway, $"{givenAway} edits left out because a decision chose another version");
        t.That(run.Log.Count(l => l.StartsWith("skipped", StringComparison.Ordinal)) == undecided, "one log line per skipped set");
        t.None(Verify.Sets(run, Outcome.Applied, expectNew: true), "every applied edit has its new value after the merge");
        t.None(Verify.Sets(run, Outcome.AlreadyPresent, expectNew: true), "every already present set holds its new values");
        t.None(Verify.Sets(run, Outcome.Undecided, expectNew: false), "every undecided set keeps the base game's values");
        t.None(Verify.Issues(run), "the merge records no data problems against the mod");
        foreach (var source in run.Files.Sources)
        {
            int n = source.ChangeSets.Count;
            int applied = source.ChangeSets.Count(s => run.Summary.Outcomes[s.Id] == Outcome.Applied);
            int present = source.ChangeSets.Count(s => run.Summary.Outcomes[s.Id] == Outcome.AlreadyPresent);
            int edits = source.ChangeSets.Where(s => run.Summary.Outcomes[s.Id] == Outcome.Applied).Sum(s => s.Edits.Count(e => !run.Summary.LeftOutByDecision.Contains(e.Id)));
            int replacedSets = source.ChangeSets.Count(s => run.Summary.Outcomes[s.Id] == Outcome.Replaced);
            int replacedEdits = source.ChangeSets.Sum(s => s.Edits.Count(e => run.Summary.ReplacedByRule.ContainsKey(e.Id)));
            Console.WriteLine($"    {source.Source}: {n} sets, {source.ChangeSets.Sum(s => s.Edits.Count)} edits; {applied} sets applied ({edits} edits), "
                + $"{present} already present ({source.ChangeSets.Where(s => run.Summary.Outcomes[s.Id] == Outcome.AlreadyPresent).Sum(s => s.Edits.Count)} edits), "
                + $"{replacedSets} sets made by the race rules ({replacedEdits} edits in all), "
                + $"{source.ChangeSets.Sum(s => s.Edits.Count(e => run.Summary.LeftOutByDecision.Contains(e.Id)))} edits left out by decisions");
        }
        FoodRaids(t, run);
    }

    /// <summary>
    /// Crunk's food-raid fix with conflict G decided for Crunk: both of its sets apply, the added retreat and victory packages exist and the two
    /// campaigns use them, and the Assault Town package no longer loots food while desperate.
    /// </summary>
    static void FoodRaids(Checks t, RunResult run)
    {
        // Crunk's food-raid sets, found by what they edit (the raid campaigns and the packages they use), not by their description.
        var sets = AllSets(run).Where(s => s.Source == "crunk" && s.Category == "AI" && s.Edits.Any(e =>
            (e.RecordType == "FactionCampaign" && e.Record != "99187-Dialogue.mod")
            || e.RecordName.Trim() is "Retreat and loot food" or "Retreat and DONT loot food" or "Assault Town and loot food")).ToList();
        t.That(sets.Count > 0, $"food raids: Crunk's sets found ({sets.Count})");
        foreach (var set in sets)
            t.That(run.Summary.Outcomes[set.Id] == Outcome.Applied, $"food raids: {set.Id} ({set.Edits.Count} edits) applied as one set");

        var dont = run.Data.Find("30-CrunkTweakCompilation.mod");
        t.That(dont?.Name == "Retreat and DONT loot food", "food raids: the added 'Retreat and DONT loot food' package exists");
        foreach (string campaign in new[] { "62171-Dialogue.mod", "64204-Dialogue.mod" })
        {
            var c = run.Data.Find(campaign)!;
            bool uses = c.GetReferences("retreat AI leader").Select(r => r.TargetStringId).SequenceEqual(["30-CrunkTweakCompilation.mod"])
                && c.GetReferences("victory AI leader").Select(r => r.TargetStringId).SequenceEqual(["16-AIFixes.mod"]);
            t.That(uses, $"food raids: {c.Name} retreats with 'Retreat and DONT loot food' and wins with 'Retreat and loot food'");
        }

        var assault = run.Data.Find("1532480-rebirth.mod")!.GetReferences("Leader AI Goals").Select(r => r.TargetStringId).ToList();
        t.That(!assault.Contains("2590-gamedata.base"), "food raids (G): Assault Town no longer has the desperate food-looting goal");
    }

    /// <summary>
    /// Each shipped decision holds in the merged data: the chosen source's value (or the base game's for vanilla) is what the merge gives, and
    /// every other source's version of it is left out. Prints each conflict's outcome.
    /// </summary>
    static void DecisionsTakeEffect(Checks t)
    {
        var run = Harness.Run(Harness.BaseGame());
        var current = new CurrentData(run.Data);
        var edits = run.Files.Sources.SelectMany(f => f.ChangeSets.SelectMany(s => s.Edits.Select(e => (f.Source, Edit: e))))
            .GroupBy(x => EditKeys.Of(x.Edit))
            .ToDictionary(g => g.Key, g => g.ToList());
        // 0.2.0: the 18 of 0.1.0 and 32 with the small mods (user decisions 2a, 3a, 4c, 10a, 14a, 15a and N1).
        t.That(run.Files.Conflicts.Conflicts.Count == 74 && run.Files.Conflicts.Conflicts.All(c => c.Decision.Trim().Length > 0),
            $"74 conflicts, all decided ({run.Files.Conflicts.Conflicts.Count})");
        foreach (var c in run.Files.Conflicts.Conflicts)
        {
            string decision = c.Decision.Trim();
            var versions = edits.GetValueOrDefault(c.Key) ?? [];
            var chosen = versions.FirstOrDefault(v => v.Source == decision).Edit;
            var have = current.Of(chosen ?? versions[0].Edit);
            var want = chosen is null ? versions[0].Edit.Expected : chosen.New;
            var others = versions.Where(v => v.Source != decision).ToList();
            bool othersOut = others.All(v => run.Summary.LeftOutByDecision.Contains(v.Edit.Id));
            t.That(RecordValues.Same(have, want) && othersOut,
                $"{c.RecordName} {c.Field}: {decision} -> {RecordValues.Text(have)} (base {c.Vanilla}; left out: "
                + $"{(others.Count == 0 ? "none" : string.Join(", ", others.Select(o => $"{o.Source} {RecordValues.Text(o.Edit.New)}")))})");
        }

        var skin = run.Data.Find(SkinBandits)!;
        t.That(Relation(skin, SkeletonLegion) is null, $"I (upk): the Skin Bandits have no relation entry for the Skeleton Legion "
            + $"({(Relation(skin, SkeletonLegion)?.ToString() ?? "none")}: the lower of the two default relations)");
        t.That(Relation(skin, SkeletonBandits) == NewRef(run, "crunk", SkinBandits, SkeletonBandits), "...and Crunk's relation to the Skeleton Bandits, in no conflict, applies");
        t.That(run.Data.Find(King)!.GetInt("inventory w") == NewInt(run, "crunk", King, "inventory w"), "J (crunk): the King's inventory takes Crunk's width");
    }

    /// <summary>
    /// What the data leaves out stays out: no edit names a file only a mod's folder holds; the change sets <c>left-out-assets.md</c> lists are
    /// not in the data; Shidan's coloured clothes and UPK's Slopeless part are not applied.
    /// </summary>
    static void LeftOutParts(Checks t)
    {
        var run = Harness.Run(Harness.BaseGame());
        var files = AllSets(run).SelectMany(s => s.Edits).SelectMany(Filenames).ToList();
        // 0.2.0, D4(a): the exceptions are this mod's own pictures, which it ships: the Foodcube's and (0.3.0) the white gorillo's.
        const string Icon = @".\mods\KenshiPatchesAndFixesMeitou\icons\Foodcube_2x2.png", Fur = @".\mods\KenshiPatchesAndFixesMeitou\textures\KpafWhiteGorilloFur.dds";
        t.That(files.Count > 0 && files.Count(f => f == Icon) == 1 && files.Count(f => f == Fur) == 2
            && files.Where(f => f != Icon && f != Fur).All(f => !f.Replace('\\', '/').TrimStart('.', '/').StartsWith("mods/", StringComparison.OrdinalIgnoreCase)),
            $"no edit points a field at another mod's folder ({files.Count} filename values: under the game's data, and this mod's own Foodcube and fur pictures)");

        string report = File.ReadAllText(Path.Combine(Harness.ModFolder, "../../../left-out-assets.md"));
        var listed = System.Text.RegularExpressions.Regex.Matches(report, @"^- `([^`]+)`", System.Text.RegularExpressions.RegexOptions.Multiline)
            .Select(m => m.Groups[1].Value).ToList();
        var ids = AllSets(run).Select(s => s.Id).ToHashSet();
        t.That(listed.Count > 0 && listed.All(l => !ids.Contains(l)), $"none of the {listed.Count} change sets left out for files is in the data");
        t.That(run.Data.Find("47664-Dialogue.mod")!.GetReferences("clothing").All(r => run.Data.Find(r.TargetStringId) is not null),
            "the Skin bandit names no Scorchlander skin item that is not there (that set is left out)");

        var dyes = AllSets(run).SelectMany(s => s.Edits).Where(e => e.Field == "dont colorise" || (e.Content?.Fields.Any(f => f.Field == "dont colorise" && f.Value.ValueKind == System.Text.Json.JsonValueKind.False) ?? false));
        t.That(!dyes.Any(e => e.Id.StartsWith("shidan:", StringComparison.Ordinal)), "no Shidan edit turns dont colorise off or adds a dyed item");
        var samurai = run.Data.Records.Values.First(r => r.Name == "Samurai Armour" && r.Type == FcsRecordType.Armour);
        // 0.2.0: Vanilla Armor Colors (merged whole, as the player had it) turns it off on 25 armours, Samurai Armour among them; Shidan's own
        // coloured items stay out.
        var colours = AllSets(run).Where(s => s.Source == "armorcolors").SelectMany(s => s.Edits).Single(e => e.Record == samurai.StringId);
        t.That(samurai.GetBool("dont colorise") == colours.New.Value!.Value.GetBoolean(),
            "Samurai Armour's dont colorise is Vanilla Armor Colors' value, not Shidan's (Meitou's dye setting covers Shidan's part)");

        string[] slope = ["max slope", "vertical position tolerance", "match slope", "footprint vertical", "above ground", "affects footprint"];
        var slopeEdits = AllSets(run).Where(s => s.Source == "upk").SelectMany(s => s.Edits).Where(e => slope.Contains(e.Field)).ToList();
        t.That(slopeEdits.Count <= 2 && slopeEdits.All(e => e.Field != "max slope"),
            $"no Slopeless edit is in the data (left: {string.Join(", ", slopeEdits.Select(e => $"{e.RecordName} {e.Field}"))}, from other entries)");
    }

    /// <summary>
    /// The two UPK edits left out by user decision are not in the data and not applied (Corpse Flies keeps cutoff 50, the Swamp Turtle names no
    /// weapon); UPK's other 23 ambient sound cutoffs and its Swamp Turtle attack type still apply.
    /// </summary>
    static void LeftOutByUser(Checks t)
    {
        var run = Harness.Run(Harness.BaseGame());
        var edits = AllSets(run).SelectMany(s => s.Edits).ToList();
        string flies = "upk:95425-sfx.mod|field|float:cutoff", weapon = "upk:3988-gamedata.base|ref|weapon|3968-gamedata.base";
        t.That(!edits.Any(e => e.Id == flies || e.Id == weapon), "neither edit is in the data");

        // 0.2.0: General Balance Fixes (merged whole, as the player had it) sets its own Corpse Flies cutoff; UPK's stays left out.
        float flyCutoff = AllSets(run).Where(s => s.Source == "generalbalance").SelectMany(s => s.Edits).Single(e => e.Record == "95425-sfx.mod").New.Value!.Value.GetSingle();
        t.That(run.Data.Find("95425-sfx.mod")!.GetFloat("cutoff") == flyCutoff && flyCutoff != 50,
            $"Corpse Flies takes General Balance Fixes' cutoff {flyCutoff}, not UPK's (MeitouClient's Quiet corpse flies covers UPK's)");
        var turtle = run.Data.Find("3988-gamedata.base")!;
        t.That(!turtle.GetReferences("weapon").Any(), "the Swamp Turtle names no weapon (MeitouClient's Swamp turtle attacks covers it)");
        t.That(turtle.GetInt("attack type") == NewInt(run, "upk", "3988-gamedata.base", "attack type"), "UPK's Swamp Turtle attack type still applies");

        var sounds = AllSets(run).Where(s => s.Source == "upk").SelectMany(s => s.Edits.Select(e => (Set: s, Edit: e)))
            .Where(x => x.Edit.RecordType == "AmbientSound" && x.Edit.Field == "cutoff").ToList();
        int applied = sounds.Count(x => run.Summary.Outcomes[x.Set.Id] == Outcome.Applied
            && Math.Abs(run.Data.Find(x.Edit.Record)!.GetFloat("cutoff") - x.Edit.New.Value!.Value.GetSingle()) < 1e-4);
        // 0.2.0, decision 15a: Torch Fire's cutoff is General Balance Fixes' 10, so UPK's edit there is left out.
        var torch = sounds.Single(x => x.Edit.Record == "95424-sfx.mod");
        t.That(sounds.Count == 23 && applied == 22 && run.Summary.LeftOutByDecision.Contains(torch.Edit.Id) && run.Data.Find("95424-sfx.mod")!.GetFloat("cutoff") == 10,
            $"UPK's other ambient sound cutoffs apply ({applied} of {sounds.Count}; 22 expected, Torch Fire's taken by General Balance Fixes' 10, decision 15a)");
    }

    /// <summary>
    /// A value another mod changed makes its set skip whole: Garru's single edit, and the Animal Feeder's 15 edits when only one of them differs.
    /// </summary>
    static void ChangedByOtherMod(Checks t)
    {
        int baseApplied = Harness.Run(Harness.BaseGame()).Summary.Count(Outcome.Applied);
        var db = Harness.BaseGame();
        Harness.OtherMod(db, Change(db, Garru, r => r.Floats["hunger rate"] = 1.8f));
        Harness.OtherMod(db, Change(db, Feeder, r => r.Ints["storage size width"] = 30));
        var run = Harness.Run(db);

        var garru = SetOf(run, Garru, "crunk", "hunger rate");
        var feeder = SetOf(run, Feeder, "crunk");
        t.That(run.Summary.Outcomes[garru.Id] == Outcome.Changed, "Garru's hunger set is skipped");
        t.That(run.Data.Find(Garru)!.GetFloat("hunger rate") == 1.8f, "Garru keeps the other mod's 1.8");
        t.That(run.Summary.Outcomes[feeder.Id] == Outcome.Changed, "the Animal Feeder set is skipped");
        t.None(Unchanged(run, feeder, except: "storage size width"), "none of the feeder's other 14 edits is applied");
        t.That(run.Log.Any(l => l.Contains(Garru) && l.Contains("hunger rate") && l.Contains("1.8")), "the skip line names record, field and value");
        t.That(run.Summary.Count(Outcome.Applied) == baseApplied - 2, $"the other sets still apply ({run.Summary.Count(Outcome.Applied)} of {baseApplied})");
    }

    /// <summary>
    /// When a record a set adds is already loaded, the set is skipped and none of its edits (the characters given robotics) is applied.
    /// </summary>
    static void AddedRecordExists(Checks t)
    {
        var db = Harness.BaseGame();
        Harness.OtherMod(db, new FcsRecord { StringId = RoboticsTask, RecordType = FcsRecordType.AiTask, Name = "Robotics" });
        var run = Harness.Run(db);

        var set = SetOf(run, RoboticsTask, "crunk");
        t.That(run.Problem is null, "the merge check accepts the queued changes", run.Problem ?? "");
        t.That(run.Summary.Outcomes[set.Id] == Outcome.Exists, $"the robotics set is skipped ({run.Summary.Outcomes[set.Id]})");
        t.None(Unchanged(run, set, except: null, skipRecord: RoboticsTask), $"none of its other {set.Edits.Count - 1} edits is applied");
        t.That(run.Log.Any(l => l.Contains(RoboticsTask) && l.Contains("already exists")), "the skip line says the record exists");
    }

    /// <summary>
    /// A decision naming the source applies its edit; one naming another source or vanilla leaves the edit out and applies the rest of the set;
    /// skip and an unreadable decision skip the set.
    /// </summary>
    static void DecisionsWork(Checks t)
    {
        var run = Harness.Run(Harness.BaseGame(), adjust: f => Decide(f, (KingKey, "upk"), (SkinKey, "crunk"), (RaidKey, "skip")));
        var king = run.Data.Find(King)!;
        var skin = run.Data.Find(SkinBandits)!;
        t.That(king.GetInt("inventory w") == NewInt(run, "upk", King, "inventory w"), $"decision upk: the King's inventory takes UPK's width ({king.GetInt("inventory w")})");
        t.That(Relation(skin, SkeletonLegion) == NewRef(run, "crunk", SkinBandits, SkeletonLegion), "decision crunk: Crunk's relation to the Skeleton Legion applies");
        t.That(Relation(skin, SkeletonBandits) == NewRef(run, "crunk", SkinBandits, SkeletonBandits), "...and the rest of that set (the Skeleton Bandits) applies");
        var raidSets = AllSets(run).Where(s => s.Edits.Any(e => EditKeys.Of(e) == RaidKey)).ToList();
        t.That(raidSets.Count == 3 && raidSets.All(s => run.Summary.Outcomes[s.Id] == Outcome.Undecided) && run.Log.Any(l => l.Contains("decided 'skip'")),
            $"decision skip: the {raidSets.Count} sets holding the raid goal are skipped");
        t.None(Verify.Sets(run, Outcome.Undecided, expectNew: false), "...and keep the base game's values");

        var other = Harness.Run(Harness.BaseGame(), adjust: f => Decide(f, (KingKey, "vanilla"), (SkinKey, "shidan")));
        var crunkKing = SetOf(other, King, "crunk");
        t.That(other.Summary.Outcomes[crunkKing.Id] == Outcome.DecidedAway, "decision vanilla: Crunk's King set is left out");
        t.That(other.Data.Find(King)!.GetInt("inventory w") == 4, "...and the King keeps the base 4");
        t.That(other.Log.Any(l => l.Contains("'shidan'") && l.Contains("treated as undecided")), "a decision naming no source of the conflict is logged");
        t.That(other.Summary.Outcomes[SetOf(other, SkinBandits, "crunk", list: "relations").Id] == Outcome.Undecided, "...and its set is skipped");
    }

    /// <summary>
    /// Switching off any source, kind or heading switches off exactly those sets, which keep the base game's values; every heading in the data
    /// has a toggle.
    /// </summary>
    static void Toggles(Checks t)
    {
        var baseRun = Harness.Run(Harness.BaseGame());
        var sets = AllSets(baseRun).ToList();
        // 0.2.0: a small mod's (and the contracts') one heading is switched by its source row alone.
        var headings = sets.Select(s => (s.Source, s.Category)).Distinct().ToList();
        var missing = headings.Where(x => new PatchSettings().CategoryOn(x.Source, x.Category) is null
            && !(new PatchSettings().SourceOn(x.Source) is not null && headings.Count(h => h.Source == x.Source) == 1)).ToList();
        t.That(missing.Count == 0, $"every heading has a toggle, or is the one heading of a source its row switches ({headings.Count} headings)",
            string.Join(", ", missing));

        foreach (var (source, category) in sets.Select(s => (s.Source, s.Category)).Distinct())
        {
            var settings = new PatchSettings();
            Property(settings, source, category).SetValue(settings, false);
            var run = Harness.Run(Harness.BaseGame(), settings);
            var off = run.Summary.Outcomes.Where(o => o.Value == Outcome.Off).Select(o => o.Key).ToHashSet();
            var want = sets.Where(s => s.Source == source && s.Category == category && !Replaced(run, s)).Select(s => s.Id).ToHashSet();
            t.That(off.SetEquals(want) && OffKeepsBase(run).Count == 0,
                $"{source} {category} off: its {want.Count} sets are off and keep the base values ({off.Count})");
        }

        foreach (var (source, flag) in new[] { ("upk", "Upk"), ("shidan", "Shidan"), ("crunk", "Crunk"), ("meitou", "Meitou"), ("rules", "RaceRules") })
        {
            var settings = new PatchSettings();
            typeof(PatchSettings).GetProperty(flag)!.SetValue(settings, false);
            var run = Harness.Run(Harness.BaseGame(), settings);
            var off = run.Summary.Outcomes.Where(o => o.Value == Outcome.Off).Select(o => o.Key).ToHashSet();
            t.That(off.SetEquals(sets.Where(s => s.Source == source && !Replaced(run, s)).Select(s => s.Id)) && run.Problem is null
                && OffKeepsBase(run).Count == 0,
                $"{source} off: its {off.Count} sets are off and keep the base values; {run.Changes} changes from the others");
        }

        foreach (var (kind, flag) in new[] { (Kinds.Fix, "Fixes"), (Kinds.Balance, "Balance"), (Kinds.Qol, "QualityOfLife") })
        {
            var settings = new PatchSettings();
            typeof(PatchSettings).GetProperty(flag)!.SetValue(settings, false);
            var run = Harness.Run(Harness.BaseGame(), settings);
            int want = sets.Count(s => s.Kind == kind && !Replaced(run, s));
            t.That(run.Summary.Count(Outcome.Off) == want, $"{flag} off: the {want} {kind} sets are off ({run.Summary.Count(Outcome.Off)})");
        }

        var none = new PatchSettings();
        foreach (var x in PatchSettings.Toggles.Where(x => x.Scope == ToggleScope.Source)) none.Set(x.Key, false);
        var nothing = Harness.Run(Harness.BaseGame(), none);
        t.That(nothing.Changes == 0, $"every source and the race rules off: nothing is queued ({nothing.Changes} changes)");
    }

    /// <summary>
    /// Shidan's NPC gear toggle: off, every NPC gear set is off and those NPCs keep the base equipment lists; Shidan's other changes to the same
    /// characters (races, stats) still apply.
    /// </summary>
    static void NpcGear(Checks t)
    {
        var run = Harness.Run(Harness.BaseGame(), new PatchSettings { ShidanNpcGear = false });
        var gear = AllSets(run).Where(s => s.Source == "shidan" && s.Category == "NPC gear").ToList();
        int edits = gear.Sum(s => s.Edits.Count);
        int npcs = gear.SelectMany(s => s.Edits).Where(e => e.RecordType == "Character").Select(e => e.Record).Distinct().Count();
        t.That(gear.Count > 0 && gear.All(s => run.Summary.Outcomes[s.Id] == Outcome.Off), $"NPC gear off: its {gear.Count} sets ({edits} edits, {npcs} NPCs) are off");
        t.None(OffKeepsBase(run), "NPC gear off: those NPCs keep the base game's equipment");
        string[] lists = ["robot limbs", "weapons", "clothing", "inventory"];
        t.That(AllSets(run).Where(s => s.Source == "shidan" && s.Category != "NPC gear").SelectMany(s => s.Edits).All(e => e.RecordType != "Character" || !lists.Contains(e.List)),
            "every Shidan equipment edit sits under NPC gear");
        var others = AllSets(run).Where(s => s.Source == "shidan" && s.Category != "NPC gear").ToList();
        t.That(others.All(s => run.Summary.Outcomes[s.Id] != Outcome.Off), $"Shidan's other {others.Count} sets are not switched off");
        var littleJon = run.Data.Find("1355-gamedata.base")!;
        t.That(littleJon.GetReferences("race").Any(r => r.TargetStringId == "17-gamedata.quack"), "Little Jon's race list (A, shidan) still applies");
    }

    /// <summary>
    /// The kinds of equipment list a by-list set of NPC gear holds: a list that only qualifies another (weapon level, armour grade) goes with it.
    /// </summary>
    static string ListKind(string? list) => list switch { "weapon level" => "weapons", "armour grade" => "clothing", null => "", _ => list };

    /// <summary>
    /// Shidan's NPC gear: the four placeholder limbs it adds in one set, first; then each NPC's equipment split by kind of list (robot limbs,
    /// weapons, clothing, carried items), one set each. Only the robot limbs sets name the placeholders and require their set. Edits that must
    /// apply together stay in one set: all of one list's entries on an NPC (a removal and its replacement, a left and right limb), and the
    /// weapon level with the weapons it qualifies. The troubleshooting helper never turns the limbs' set off alone.
    /// </summary>
    static void SplitGear(Checks t)
    {
        var files = DataFiles.Load(Harness.ModFolder, _ => { });
        var all = files.Sources.First(f => f.Source == "shidan").ChangeSets;
        var gear = all.Where(s => s.Category == "NPC gear").ToList();
        var (shared, needing, added) = Shared(gear);
        t.That(shared is not null && added.Count == 4 && shared.Edits.All(e => e.Op == EditOps.AddRecord) && needing.Count == 118,
            $"one set adds the {added.Count} placeholder limbs; {needing.Count} NPC sets require it");
        t.That(needing.All(s => all.IndexOf(s) > all.IndexOf(shared!)), "the added records' set comes before every set needing it");

        var npcSets = gear.Where(s => s != shared).ToList();
        int npcs = npcSets.Select(s => s.Edits[0].Record).Distinct().Count();
        t.That(npcSets.All(s => s.Edits.Select(e => e.Record).Distinct().Count() == 1 && s.Edits.All(e => e.RecordType == "Character")),
            $"each of the {npcSets.Count} NPC sets edits one character ({npcs} characters)");
        var mixed = npcSets.Where(s => s.Edits.Select(e => ListKind(e.List)).Distinct().Count() != 1).Select(s => s.Id).ToList();
        t.None(mixed, "each NPC set holds one kind of list");
        var kinds = npcSets.GroupBy(s => ListKind(s.Edits[0].List)).ToDictionary(g => g.Key, g => g.Count());
        t.That(kinds.Keys.Order().SequenceEqual(["clothing", "inventory", "robot limbs", "weapons"]),
            $"kinds of list: {string.Join(", ", kinds.OrderBy(k => k.Key).Select(k => $"{k.Key} {k.Value}"))}");
        var torn = npcSets.SelectMany(s => s.Edits.Select(e => (Key: e.Record + "|" + ListKind(e.List), s.Id))).GroupBy(x => x.Key)
            .Where(g => g.Select(x => x.Id).Distinct().Count() > 1).Select(g => g.Key).ToList();
        t.None(torn, "all of one list's entries on an NPC are in one set (no NPC's list is spread over two sets)");

        var limbsNamed = needing.Where(s => !s.Edits.Any(e => e.Target is { } x && added.Contains(x)) || s.Edits.Any(e => e.List != "robot limbs"))
            .Select(s => s.Id).ToList();
        t.None(limbsNamed, "each set requiring the limbs is a robot limbs set naming one of them");
        var others = npcSets.Where(s => s.Requires is null).SelectMany(s => s.Edits).Where(e => e.Target is { } x && added.Contains(x)).ToList();
        t.That(others.Count == 0, "no other set names the added limbs");

        // The pairs the grouping rules keep together, on real NPCs.
        ChangeSet SetHolding(string npc, string list, string target) =>
            npcSets.Single(s => s.Edits.Any(e => e.RecordName.Trim() == npc && e.List == list && e.TargetName == target));
        var antiSlaver = SetHolding("Anti-Slaver", "weapon level", "Catun Scrapmaster");
        t.That(antiSlaver == SetHolding("Anti-Slaver", "weapons", "Katana") && antiSlaver.Edits.All(e => e.List is "weapons" or "weapon level"),
            "Anti-Slaver's weapon level (Catun Scrapmaster) is in the set of the weapons it qualifies");
        t.That(SetHolding("Royal Soldier Drone", "weapons", "Polearm") == SetHolding("Royal Soldier Drone", "weapons", "Heavy Polearm"),
            "Royal Soldier Drone: the Polearm's removal and the Heavy Polearm replacing it are in one set");
        t.That(SetHolding("Royal Soldier Drone", "clothing", "Rag Loincloth") == SetHolding("Royal Soldier Drone", "clothing", "Armoured Rag Skirt"),
            "Royal Soldier Drone: the Rag Loincloth's removal and the clothing replacing it are in one set");
        t.That(SetHolding("Dust Boss", "robot limbs", "Skeleton Arm (left)") == SetHolding("Dust Boss", "robot limbs", "Skeleton Arm (right)")
            && SetHolding("Dust Boss", "robot limbs", "Skeleton Leg (left)") == SetHolding("Dust Boss", "robot limbs", "Skeleton Arm (right)"),
            "Dust Boss: both arms and both legs are in one robot limbs set");

        var bisect = new Bisect(files);
        var narrowed = bisect.SetsOf(new PatchSettings(), nameof(PatchSettings.ShidanNpcGear));
        t.That(!narrowed.Contains(shared!) && narrowed.Count == gear.Count - 1,
            $"the troubleshooting helper narrows NPC gear over {narrowed.Count} sets, never the limbs' set alone");
    }

    /// <summary>
    /// Another mod changing one entry of an NPC's list skips that list's set alone: the NPC's other lists, the other NPCs and the limbs' set still
    /// apply, and the NPC ends up with Shidan's other lists and the other mod's entry.
    /// </summary>
    static void SplitGearClash(Checks t)
    {
        var files = DataFiles.Load(Harness.ModFolder, _ => { });
        var gear = files.Sources.First(f => f.Source == "shidan").ChangeSets.Where(s => s.Category == "NPC gear").ToList();
        var (shared, _, _) = Shared(gear);
        var byNpc = gear.Where(s => s != shared).GroupBy(s => s.Edits[0].Record).Where(g => g.Count() == 4).OrderBy(g => g.Key, StringComparer.Ordinal).ToList();
        var mine = byNpc[byNpc.Count / 2].ToList();
        var weapons = mine.Single(s => s.Edits.Any(e => e.List == "weapons"));
        var edit = weapons.Edits.First(e => e.Op == EditOps.Reference && e.List == "weapons" && e.Expected.State == States.Value);
        var db = Harness.BaseGame();
        Harness.OtherMod(db, Change(db, edit.Record, r => r.References["weapons"] = [new FcsReference(edit.Target!, 7, 7, 7)]));
        var run = Harness.Run(db);

        string npc = edit.RecordName.Trim();
        var rest = mine.Where(s => s != weapons).ToList();
        t.That(run.Summary.Outcomes[weapons.Id] == Outcome.Changed, $"{npc}'s weapons set is skipped ({run.Summary.Outcomes[weapons.Id]})");
        t.That(rest.All(s => run.Summary.Outcomes[s.Id] == Outcome.Applied),
            $"{npc}'s {string.Join(", ", rest.Select(s => ListKind(s.Edits[0].List)))} sets still apply");
        t.None(Verify.Sets(run, Outcome.Applied, expectNew: true).Where(x => rest.Any(s => x.Contains(s.Edits[0].Record))).ToList(),
            $"{npc} holds Shidan's entries of those lists");
        t.None(Unchanged(run, weapons, except: null).Where(x => !x.Contains(edit.Target!)).ToList(),
            $"none of {npc}'s other weapons edits is applied (the list stays as the other mod left it)");
        // 0.2.0, decision 10a: the Mercenary Captain's carried-items set holds only the repair kit NPCs Have Skeleton Repair Kits sets: left out whole.
        var wrong = gear.Except(mine).Where(s => run.Summary.Outcomes[s.Id] is not (Outcome.Applied or Outcome.AlreadyPresent or Outcome.DecidedAway)).Select(s => s.Id).ToList();
        t.None(wrong, $"the other {gear.Count - mine.Count} NPC gear sets (the limbs' set included) still apply");
    }

    /// <summary>
    /// The placeholder limbs' set not applying skips exactly the robot limbs sets that need it (one log line each), and no NPC names a limb that
    /// is not there; the same NPCs' weapons, clothing and carried items still apply.
    /// </summary>
    static void SplitGearLimbsFail(Checks t)
    {
        var files = DataFiles.Load(Harness.ModFolder, _ => { });
        var gear = files.Sources.First(f => f.Source == "shidan").ChangeSets.Where(s => s.Category == "NPC gear").ToList();
        var (shared, needing, added) = Shared(gear);
        var cut = Harness.Run(Harness.BaseGame(), adjust: f => Break(f, shared!, needing[0]));
        var npcs = needing.Select(s => s.Edits[0].Record).ToHashSet(StringComparer.Ordinal);
        var notSkipped = needing.Where(s => cut.Summary.Outcomes[s.Id] != Outcome.NeedsSet).Select(s => s.Id).ToList();
        var dangling = npcs.Where(r => added.Any(a => cut.Data.Find(r)!.GetReferences("robot limbs").Any(x => x.TargetStringId == a))).ToList();
        t.That(cut.Summary.Outcomes[shared!.Id] == Outcome.Changed && notSkipped.Count == 0 && dangling.Count == 0 && added.All(a => cut.Data.Find(a) is null),
            $"the limbs' set skipped: all {needing.Count} robot limbs sets skip as needing it; no NPC names a missing limb",
            string.Join(", ", notSkipped.Concat(dangling).Take(5)));
        t.That(cut.Log.Count(l => l.Contains("it needs " + shared.Id, StringComparison.Ordinal)) == needing.Count, "one log line per set skipped for it");
        var sameNpcs = gear.Where(s => s != shared && s.Requires is null && npcs.Contains(s.Edits[0].Record)).ToList();
        var notApplied = sameNpcs.Where(s => cut.Summary.Outcomes[s.Id] is not (Outcome.Applied or Outcome.AlreadyPresent or Outcome.DecidedAway)).Select(s => s.Id).ToList();
        t.That(sameNpcs.Count > 0 && notApplied.Count == 0,
            $"those NPCs' {sameNpcs.Count} other sets (weapons, clothing, carried items) still apply", string.Join(", ", notApplied.Take(5)));
    }

    /// <summary>
    /// UPK's Guards Give a Shit AI set, split per record: the five records UPK adds (which name one another) in one set, first, and each of the 24
    /// AI packages it changes in a set of its own requiring it. LivingWorld's change to the "hang out in a bar" goals skips that package's set
    /// alone; the added records' set not applying skips all 24.
    /// </summary>
    static void SplitGuards(Checks t)
    {
        var files = DataFiles.Load(Harness.ModFolder, _ => { });
        var all = files.Sources.First(f => f.Source == "upk").ChangeSets;
        var guards = all.Where(s => s.Category == "Gameplay" && s.Id.Contains("/guards-give-a-shit-ai-en", StringComparison.Ordinal)).ToList();
        var (shared, needing, added) = Shared(guards);
        int parts = guards.Count(s => !s.Id.EndsWith("/guards-give-a-shit-ai-en", StringComparison.Ordinal));
        t.That(shared is not null && added.Count == 5 && shared.Edits.Count == 5 && needing.Count == 27 && guards.Count == 28 && parts == 3
            && needing.All(s => s.Edits.Select(e => e.Record).Distinct().Count() == 1) && guards.Sum(s => s.Edits.Count) == 47,
            $"Guards Give a Shit: one set adds UPK's {added.Count} AI records; {needing.Count} sets of one AI package each require it, {parts} of them "
                + $"the part a standalone mod makes, split off ({guards.Sum(s => s.Edits.Count)} edits)");
        t.That(needing.All(s => all.IndexOf(s) > all.IndexOf(shared!)), "the added records' set comes before every set needing it");
        var namesOther = guards.SelectMany(s => s.Edits.Where(e => e.Target is { } x && guards.Any(o => o != s && o != shared && o.Edits[0].Record == x)))
            .Select(e => e.Id).ToList();
        t.None(namesOther, "no package's set names a record of another package's set (they are independent)");

        const string Bar = "14499-gamedata.base";
        var bar = needing.Single(s => s.Edits[0].Record == Bar && s.ProvidedBy is null);
        var edit = bar.Edits.First(e => e.Expected.State == States.Value);
        var db = Harness.BaseGame();
        Harness.OtherMod(db, Change(db, Bar, r => r.References[edit.List!] = [new FcsReference(edit.Target!, 0, 24, 9)]));
        var run = Harness.Run(db);
        var wrong = guards.Where(s => s != bar && run.Summary.Outcomes[s.Id] != Outcome.Applied).Select(s => s.Id).ToList();
        t.That(run.Summary.Outcomes[bar.Id] == Outcome.Changed && wrong.Count == 0,
            $"another mod changing \"hang out in a bar\"'s {edit.List} skips that set alone; the other {guards.Count - 1} sets apply",
            string.Join(", ", wrong.Take(5)));

        var cut = Harness.Run(Harness.BaseGame(), adjust: f => Break(f, shared!, needing[0]));
        t.That(cut.Summary.Outcomes[shared!.Id] == Outcome.Changed && needing.All(s => cut.Summary.Outcomes[s.Id] == Outcome.NeedsSet),
            $"the added records' set not applying ({cut.Summary.Outcomes[shared.Id]}): all {needing.Count} sets skip as needing it");
        var narrowed = new Bisect(files).SetsOf(new PatchSettings(), nameof(PatchSettings.UpkGameplay));
        t.That(!narrowed.Contains(shared) && needing.All(narrowed.Contains), $"the helper narrows UPK Gameplay over {narrowed.Count} sets, never the added records' set alone");
    }

    /// <summary>
    /// Makes <paramref name="shared"/> skip as changed by another mod: it gains a copy of one of <paramref name="needing"/>'s reference edits that
    /// expects an entry no one has.
    /// </summary>
    static void Break(DataFiles files, ChangeSet shared, ChangeSet needing)
    {
        var edit = needing.Edits.First(e => e.Op == EditOps.Reference);
        files.Sources.SelectMany(x => x.ChangeSets).First(s => s.Id == shared.Id).Edits.Add(new Edit
        {
            Id = "test:bogus", Op = edit.Op, Record = edit.Record, RecordName = edit.RecordName, RecordType = edit.RecordType, List = edit.List,
            Target = edit.Target, Expected = new ValueState { State = States.Value, Values = [9, 9, 9] }, New = edit.New,
        });
    }

    /// <summary>
    /// The set of <paramref name="sets"/> others require (null when none), the sets requiring it, and the records it adds.
    /// </summary>
    static (ChangeSet? Shared, List<ChangeSet> Needing, HashSet<string> Added) Shared(List<ChangeSet> sets)
    {
        var needing = sets.Where(s => s.Requires is { Count: > 0 }).ToList();
        var ids = needing.SelectMany(s => s.Requires!).Distinct().ToList();
        var shared = ids.Count == 1 ? sets.FirstOrDefault(s => s.Id == ids[0]) : null;
        var added = shared?.Edits.Where(e => e.Op == EditOps.AddRecord).Select(e => e.Record).ToHashSet(StringComparer.Ordinal) ?? [];
        return (shared, needing, added);
    }

    /// <summary>
    /// With an original mod merged first (each alone, then all three in their load order), none of that source's sets is applied again, each set
    /// adding a record is skipped as existing, and with all three loaded nothing is queued at all.
    /// </summary>
    static void OriginalsLoaded(Checks t)
    {
        foreach (var original in Originals)
        {
            var db = Harness.BaseGame();
            Load(db, original);
            var run = Harness.Run(db);
            var mine = AllSets(run).Where(s => s.Source == original.Source).ToList();
            var applied = mine.Where(s => run.Summary.Outcomes[s.Id] == Outcome.Applied).Select(s => s.Id).ToList();
            int added = mine.Count(s => s.Edits.Any(e => e.Op == EditOps.AddRecord));
            t.That(OriginalMods.Loaded(db.Files).SequenceEqual([original.File]), $"{original.Source}: the original is detected in the load order");
            t.That(applied.Count == 0 && run.Problem is null, $"{original.Source}: none of its {mine.Count} sets is applied again ({applied.Count})",
                string.Join("\n       ", applied.Take(5)));
            t.That(mine.Count(s => run.Summary.Outcomes[s.Id] == Outcome.Exists) == added, $"{original.Source}: each of its {added} sets adding a record is skipped as existing");
            Console.WriteLine("    " + run.Log.Last(l => l.Contains("change sets:")));
        }

        var all = Harness.BaseGame();
        foreach (var original in Originals) Load(all, original);
        // The storage and Foodcube mods, the 29 small mods and the contracts are not among the three originals: off here, their sets apply on
        // the base game (StorageScenarios, SmallModScenarios).
        var others = new PatchSettings();
        foreach (var x in PatchSettings.Toggles.Where(x => x.Scope == ToggleScope.Source && x.Source is not ("upk" or "shidan" or "crunk" or "meitou" or "rules")))
            others.Set(x.Key, false);
        var full = Harness.Run(all, others);
        var appliedAll = full.Summary.Outcomes.Where(o => o.Value == Outcome.Applied).Select(o => o.Key).ToList();
        var ownSets = AllSets(full).Where(s => s.Source == "meitou" && full.Summary.Outcomes[s.Id] == Outcome.Applied).ToList();
        int own = ownSets.Count, ownRecords = ownSets.SelectMany(s => s.Edits).Select(e => e.Record).Distinct(StringComparer.Ordinal).Count();
        t.That(appliedAll.All(id => id.StartsWith("meitou/", StringComparison.Ordinal)) && full.Changes == ownRecords && full.Problem is null,
            $"all three originals loaded: none of their sets is applied again; only this mod's own {own} sets, which no original makes ({full.Changes} changed records, {ownRecords} expected: the South Hive soldier drone has two)",
            string.Join(", ", appliedAll.Where(id => !id.StartsWith("meitou/", StringComparison.Ordinal)).Take(5)));
        Console.WriteLine("    " + full.Log.Last(l => l.Contains("change sets:")));
    }

    /// <summary>
    /// The saved toggles are read from the file as the game writes them; a value that does not parse keeps the default; a broken file gives the
    /// defaults and a log line.
    /// </summary>
    static void SettingsFile(Checks t)
    {
        string file = Path.Combine(Path.GetTempPath(), $"kpf-test-{Environment.ProcessId}.json");
        File.WriteAllText(file, """{"modSettings":{"KenshiPatchesAndFixesMeitou":{"CrunkMisc":"false","ShidanNpcGear":"false","UpkGraphical":"false","Fixes":"maybe","Crunk":"true"},"Other":{"Crunk":"false"}}}""");
        var log = new List<string>();
        var read = SavedSettings.ReadFrom(file, "KenshiPatchesAndFixesMeitou", log.Add);
        t.That(!read.CrunkMisc && !read.ShidanNpcGear && !read.UpkGraphical && read.Fixes && read.Crunk && log.Count == 0,
            "saved false is read (Crunk Misc, NPC gear, UPK Graphical), an unparsable value keeps the default");

        File.WriteAllText(file, "{ not json");
        var broken = SavedSettings.ReadFrom(file, "KenshiPatchesAndFixesMeitou", log.Add);
        t.That(broken.CrunkMisc && broken.ShidanNpcGear && log.Count == 1, "a broken file gives the defaults and one log line");
        File.Delete(file);
    }

    /// <summary>
    /// Two runs on fresh data queue the same changes with the same outcomes (the server and its clients must agree, docs/modding.md "Data
    /// phase": the changes are fingerprinted for mod parity).
    /// </summary>
    static void Repeatable(Checks t)
    {
        var a = Harness.Run(Harness.BaseGame());
        var b = Harness.Run(Harness.BaseGame());
        t.That(a.Changes == b.Changes && a.Summary.Outcomes.OrderBy(o => o.Key).SequenceEqual(b.Summary.Outcomes.OrderBy(o => o.Key))
            && a.Summary.LeftOutByDecision.SequenceEqual(b.Summary.LeftOutByDecision),
            $"same outcomes, same left-out edits and {a.Changes} changes both times");
        var current = new CurrentData(a.Data);
        var other = new CurrentData(b.Data);
        var differ = AllSets(a).SelectMany(s => s.Edits).Where(e => !RecordValues.Same(current.Of(e), other.Of(e))).Take(5).Select(e => e.Id).ToList();
        t.That(differ.Count == 0, "every edited value is the same in both merges", string.Join(", ", differ));
    }

    #endregion

    #region Helpers

    /// <summary>
    /// The edits of switched-off sets whose merged value is neither the base game's nor what a set still on sets there (another source making
    /// the same or a decided change to the same field); an edit a race rule that ran makes instead is the rule's, not the set's.
    /// </summary>
    internal static List<string> OffKeepsBase(RunResult run)
    {
        bool ByRule(Edit e) => run.Summary.ReplacedByRule.TryGetValue(e.Id, out string? rule)
            && run.Summary.Outcomes[rule] is Outcome.Applied or Outcome.AlreadyPresent;

        var current = new CurrentData(run.Data);
        var left = run.Summary.LeftOutByDecision.ToHashSet();
        // A record a set still on removes (0.2.0, N1: Prisoner Cages Now! removes the 'Imprisonment' research): edits of it have nothing to keep.
        var removed = AllSets(run).Where(s => run.Summary.Outcomes[s.Id] is Outcome.Applied or Outcome.AlreadyPresent)
            .SelectMany(s => s.Edits).Where(e => e.Op == EditOps.RemoveRecord).Select(e => e.Record).ToHashSet(StringComparer.Ordinal);
        var onValues = AllSets(run)
            .Where(s => run.Summary.Outcomes[s.Id] is Outcome.Applied or Outcome.AlreadyPresent)
            .SelectMany(s => s.Edits.Where(e => !left.Contains(e.Id)))
            .ToLookup(EditKeys.Of, e => e.New);
        return
        [
            .. AllSets(run)
                .Where(s => run.Summary.Outcomes[s.Id] == Outcome.Off)
                .SelectMany(s => s.Edits)
                .Where(e => !ByRule(e) && !removed.Contains(e.Record))
                .Where(e => !RecordValues.Same(current.Of(e), e.Expected) && !onValues[EditKeys.Of(e)].Any(v => RecordValues.Same(current.Of(e), v)))
                .Select(e => $"{e.Id}: {RecordValues.Text(current.Of(e))}"),
        ];
    }

    /// <summary>
    /// Whether every edit of <paramref name="set"/> was made by a race rule instead in <paramref name="run"/> (so no toggle but the rule's
    /// switches it off).
    /// </summary>
    static bool Replaced(RunResult run, ChangeSet set) => run.Summary.Outcomes[set.Id] == Outcome.Replaced;

    /// <summary>
    /// Every change set of the run's data, in source order.
    /// </summary>
    internal static IEnumerable<ChangeSet> AllSets(RunResult run) => run.Files.Sources.SelectMany(f => f.ChangeSets);

    /// <summary>
    /// Whether a decision gives <paramref name="source"/>'s <paramref name="edit"/> to another version (a source or the base game).
    /// </summary>
    static bool GivenAway(RunResult run, string source, Edit edit)
    {
        // As the engine's Decisions: the edit's own key, else a conflict over its whole record (0.2.0, N1: a record one source removes).
        var c = run.Files.Conflicts.Conflicts.FirstOrDefault(c => c.Key == EditKeys.Of(edit))
            ?? run.Files.Conflicts.Conflicts.FirstOrDefault(c => c.Key == EditKeys.Record(edit.Record));
        return c is not null && c.Versions.Any(v => v.Source == source) && c.Decision.Trim() is { Length: > 0 } d && d != source && d != "skip"
            && (d == "vanilla" || c.Versions.Any(v => v.Source == d));
    }

    /// <summary>
    /// The change set of <paramref name="source"/> holding an edit of <paramref name="record"/> (of that field or list, when given).
    /// </summary>
    static ChangeSet SetOf(RunResult run, string record, string source, string? field = null, string? list = null) =>
        AllSets(run).First(s => s.Source == source
            && s.Edits.Any(e => e.Record == record && (field is null || e.Field == field) && (list is null || e.List == list)));

    /// <summary>
    /// The toggle of a source's heading.
    /// </summary>
    static System.Reflection.PropertyInfo Property(PatchSettings settings, string source, string category)
    {
        foreach (var p in typeof(PatchSettings).GetProperties().Where(p => p.PropertyType == typeof(bool) && p.CanWrite))
        {
            var copy = new PatchSettings();
            p.SetValue(copy, false);
            if (copy.CategoryOn(source, category) == false) return p;
        }
        // A heading without a toggle of its own (0.2.0's small mods, the contracts): its source's row.
        if (settings.CategoryOn(source, category) is null && PatchSettings.Toggles.FirstOrDefault(x => x.Scope == ToggleScope.Source && x.Source == source) is { } row)
            return typeof(PatchSettings).GetProperty(row.Key)!;
        throw new InvalidOperationException($"no toggle for {source} {category}");
    }

    /// <summary>
    /// The filenames an edit sets.
    /// </summary>
    static IEnumerable<string> Filenames(Edit e)
    {
        if (e.FieldType == FieldTypes.Filename && e.New.Value is { } v && v.GetString() is { Length: > 0 } s) yield return s;
        foreach (var f in e.Content?.Fields ?? [])
        {
            if (f.FieldType == FieldTypes.Filename && f.Value.GetString() is { Length: > 0 } c) yield return c;
        }
    }

    /// <summary>
    /// Merges an original mod's file as the game would with it enabled.
    /// </summary>
    internal static void Load(GameDatabase db, (string Source, string Folder, string File) original)
    {
        // The source folders sit next to the project; KPAF_SOURCES names another folder holding them (as tools/DataGen's --sources). A source
        // that is in neither skips the scenario.
        string folder = Environment.GetEnvironmentVariable("KPAF_SOURCES") is { Length: > 0 } sources ? sources : Path.Combine(Harness.ModFolder, "../../../..");
        string path = Path.GetFullPath(Path.Combine(folder, original.Folder, original.File));
        if (!File.Exists(path)) throw new MissingModException(original.File);
        db.Apply(FcsReader.ReadFile(path), original.File);
    }

    /// <summary>
    /// The edits of <paramref name="set"/> (but those of field <paramref name="except"/> or record <paramref name="skipRecord"/>) whose merged
    /// value is not the base game's.
    /// </summary>
    static List<string> Unchanged(RunResult run, ChangeSet set, string? except, string? skipRecord = null)
    {
        var current = new CurrentData(run.Data);
        return
        [
            .. set.Edits
                .Where(e => e.Field != except && e.Record != skipRecord)
                .Where(e => !RecordValues.Same(current.Of(e), e.Expected))
                .Select(e => $"{e.Id}: {RecordValues.Text(current.Of(e))}"),
        ];
    }

    /// <summary>
    /// A change record of a loaded record, filled by <paramref name="fill"/>.
    /// </summary>
    internal static FcsRecord Change(GameDatabase db, string id, Action<FcsRecord> fill)
    {
        var known = db.Find(id)!;
        var change = new FcsRecord { StringId = id, RecordType = known.Type, Name = known.Name, Flags = 1 };
        fill(change);
        return change;
    }

    /// <summary>
    /// Sets decisions on the loaded conflict file.
    /// </summary>
    static void Decide(DataFiles files, params (string Key, string Decision)[] decisions)
    {
        foreach (var (key, decision) in decisions) files.Conflicts.Conflicts.First(c => c.Key == key).Decision = decision;
    }

    /// <summary>
    /// A faction's relation entry towards <paramref name="target"/>, or null.
    /// </summary>
    /// <summary>
    /// The value <paramref name="source"/>'s data gives a record's int field: read from the generated data, not written in the test.
    /// </summary>
    internal static int NewInt(RunResult run, string source, string record, string field) =>
        run.Files.Sources.Single(f => f.Source == source).ChangeSets.SelectMany(c => c.Edits)
            .First(e => e.Record == record && e.Field == field).New.Value!.Value.GetInt32();

    /// <summary>
    /// The first value <paramref name="source"/>'s data gives a record's reference to <paramref name="target"/>, from the generated data.
    /// </summary>
    static int? NewRef(RunResult run, string source, string record, string target) =>
        run.Files.Sources.Single(f => f.Source == source).ChangeSets.SelectMany(c => c.Edits)
            .First(e => e.Record == record && e.Target == target && e.New.Values is not null).New.Values![0];

    static int? Relation(GameRecord faction, string target) =>
        faction.GetReferences("relations").Where(r => r.TargetStringId == target).Select(r => (int?)r.Values.Value0).FirstOrDefault();

    #endregion
}
