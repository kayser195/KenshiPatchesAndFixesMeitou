using KenshiPatchesAndFixesMeitou.Engine;
using KenshiPatchesAndFixesMeitou.Model;
using KenshiPatchesAndFixesMeitou.Settings;
using KenshiPatchesAndFixesMeitou.Troubleshoot;
using Meitou.Content;
using Meitou.Data;
using Meitou.Data.Fcs;
using Meitou.Modding;

namespace EngineTests;

/// <summary>
/// This mod's own sets (data/meitou.json), the sets left out while a standalone mod that makes them is loaded (<see cref="ChangeSet.ProvidedBy"/>),
/// the no-effect marks, and Shidan's copies of UPK records being left out.
/// </summary>
static class MeitouScenarios
{
    const string GuardShifts = "55117-__dont commit.mod";
    const string RescueAddon = "112-Unofficial Patches for Kenshi.mod";
    const string GgasAddon = "5008344-GuardsGiveAShit.mod";
    const string ShopAllDay = "3108-gamedata.base";
    const string KlrLeft = "96186-Newwworld.mod";
    const string KlrRight = "96187-Newwworld.mod";
    const string GurglerHead = "96409-Dialogue.mod";
    const string SoldierDrone = "57771-Newwworld.mod";

    public static readonly (string Name, Action<Checks> Run)[] All =
    [
        ("this mod's own sets: each applies on the base game and makes its change", OwnSets),
        ("rule: another mod's value survives each of this mod's own sets", OtherModWins),
        ("standalone mod absent: the sets it provides apply", NoStandalone),
        ("GuardsGiveAShit loaded: the sets it provides are left out, nothing applies twice", WithGuardsGiveAShit),
        ("Splints loaded: the sets it provides are left out", WithSplints),
        ("a set needing a set left out for a standalone mod is skipped", NeedsProvided),
        ("this mod's own source: toggles and presets", OwnToggles),
        ("no-effect edits: applied, marked, never a troubleshooting step", NoEffect),
        ("requires: a later source may need an earlier one's set, not the other way", CrossSourceRequires),
        ("Shidan's copies of UPK records are left out", ShidanCopies),
        ("two runs with GuardsGiveAShit loaded give the same changes", RepeatableWithStandalone),
        ("0.2.0: Fix Portrate's character portraits removed; Crunk's 20 animal portrait sets stay", PortraitsRemoved),
        ("0.2.1: Shidan's 'Dead Hive' race group left out; the Deadhive races count as Hive with RecruitPrisoners", DeadHiveLeftOut),
    ];

    /// <summary>
    /// Shidan's race group "Dead Hive" (<c>5008408-Shidan's Tweaks &amp; Fixes.mod</c>).
    /// </summary>
    const string DeadHiveGroup = "5008408-Shidan's Tweaks & Fixes.mod";

    /// <summary>
    /// The three Deadhive races: Prince, Soldier, Worker.
    /// </summary>
    static readonly string[] Deadhive = ["18915-small_changes_otto.mod", "42031-rebirth.mod", "42027-rebirth.mod"];

    /// <summary>
    /// 0.2.1 (the user's decision, no setting): Shidan's race group "Dead Hive", which listed the three Deadhive races, is left out of the data
    /// (tools/DataGen LeftOut.DeadHiveGroup). With a mod that puts them under Hive (RecruitPrisoners), they showed twice in character creation and,
    /// the group being the last to list them, counted as "Dead Hive"; now they count as Hive, as on the base game with that mod. Shidan's other
    /// edits of the Deadhive races stay.
    /// </summary>
    static void DeadHiveLeftOut(Checks t)
    {
        var run = Harness.Run(Harness.BaseGame());
        var all = run.Files.Sources.SelectMany(f => f.ChangeSets).ToList();
        t.That(!all.SelectMany(s => s.Edits).Any(e => e.Record == DeadHiveGroup || e.Target == DeadHiveGroup
                || (e.Content?.References.Any(r => r.Target == DeadHiveGroup) ?? false)),
            "no edit of any data file adds, changes or names the Dead Hive race group");
        var shidan = run.Files.Sources.Single(f => f.Source == "shidan");
        t.That(shidan.LeftOut.Count(l => l.Contains("race group 'Dead Hive'", StringComparison.Ordinal)) == 1,
            "Shidan's data file says the Dead Hive race group is left out, and why");
        t.That(run.Data.Find(DeadHiveGroup) is null && run.Data.OfType(FcsRecordType.RaceGroup).Count() == Harness.BaseGame().OfType(FcsRecordType.RaceGroup).Count(),
            "on the base game no race group is added");
        t.That(Deadhive.All(r => Meitou.Data.Gameplay.Bodies.RaceGroups.Of(run.Data, r) == ""),
            "on the base game the Deadhive races are in no race group, as the base game has them");
        var kept = shidan.ChangeSets.Where(s => s.Edits.Any(e => Deadhive.Contains(e.Record))).ToList();
        t.That(kept.Count > 0 && kept.All(s => run.Summary.Outcomes[s.Id] == Outcome.Applied),
            $"Shidan's other edits of the Deadhive races stay and apply ({kept.Count} sets)");
        t.That(shidan.ChangeSets.Count(s => s.Category == "Characters") == 314, $"Shidan's Characters heading holds 314 sets ({shidan.ChangeSets.Count(s => s.Category == "Characters")})");

        var db = Harness.BaseGame();
        LoadStandalone(db, "RecruitPrisoners");
        var with = Harness.Run(db);
        const string Hive = "42901-rebirth.mod";
        t.That(Deadhive.All(r => Meitou.Data.Gameplay.Bodies.RaceGroups.Of(with.Data, r) == Hive),
            "with RecruitPrisoners, the game counts the three Deadhive races as Hive", string.Join(", ", Deadhive.Select(r => Meitou.Data.Gameplay.Bodies.RaceGroups.Of(with.Data, r))));
        var editor = Meitou.Data.Characters.PlayableRaces.Of(with.Data);
        t.That(!editor.Any(g => g.Group.Name == "Dead Hive") && editor.Single(g => g.Group.StringId == Hive).Races.Count(r => Deadhive.Contains(r.StringId)) == 3
            && editor.Count(g => g.Races.Any(r => Deadhive.Contains(r.StringId))) == 1,
            "character creation offers the Deadhive races once, under Hive, and no Dead Hive race",
            string.Join("; ", editor.Select(g => $"{g.Group.Name}: {string.Join(", ", g.Races.Select(r => r.Name))}")));
    }

    /// <summary>
    /// 0.2.0 (decision D5a): the 23 character portrait sets, their heading toggle and settings row are gone; the race portraits keep the base
    /// game's framing. Crunk's 20 animal portrait sets (from Fix Portrate (Animals)) stay under Crunk's Animals heading, whose hint names them.
    /// </summary>
    static void PortraitsRemoved(Checks t)
    {
        var run = Harness.Run(Harness.BaseGame());
        var all = run.Files.Sources.SelectMany(f => f.ChangeSets).ToList();
        t.That(!all.Any(s => s.Category == "Portraits (characters)" || s.Id.Contains("portraits-characters", StringComparison.Ordinal)),
            "no character portrait set in any data file");
        t.That(Own(run).Count() == 6 && Own(run).All(s => s.Category is "AI" or "Text"), $"this mod's own sets: 6, AI and Text only ({Own(run).Count()})");
        t.That(typeof(PatchSettings).GetProperty("MeitouPortraits") is null && PatchSettings.HeadingKey("meitou", "Portraits (characters)") is null
            && PatchSettings.Toggles.Count(x => x.Source == "meitou") == 3, "no MeitouPortraits setting or toggle; meitou has its source and 2 headings");

        var greenlander = run.Data.Find("17-gamedata.quack")!;
        var baseGreenlander = Harness.BaseGame().Find("17-gamedata.quack")!;
        t.That(greenlander.GetFloat("portrait distance") == baseGreenlander.GetFloat("portrait distance")
            && greenlander.GetFloat("portrait offset y") == baseGreenlander.GetFloat("portrait offset y"),
            $"the Greenlander keeps the base game's portrait framing ({greenlander.GetFloat("portrait distance")})");

        var animals = all.Where(s => s.Source == "crunk" && s.Edits.Any(e => e.Field?.StartsWith("portrait", StringComparison.Ordinal) == true)).ToList();
        t.That(animals.Count == 20 && animals.All(s => s.Category == "Animals"), $"Crunk's animal portrait sets: {animals.Count}, all under Animals");
        t.That(animals.All(s => run.Summary.Outcomes[s.Id] == Outcome.Applied), "all 20 apply on the base game");
        var hint = typeof(PatchSettings).GetProperty(nameof(PatchSettings.CrunkAnimals))!.GetCustomAttributes(typeof(SettingAttribute), false)
            .Cast<SettingAttribute>().Single().Hint;
        t.That(hint.StartsWith("Portraits", StringComparison.Ordinal), $"the Animals row's hint still names the portraits: \"{hint}\"");
        var off = Harness.Run(Harness.BaseGame(), new PatchSettings { CrunkAnimals = false });
        t.That(animals.All(s => off.Summary.Outcomes[s.Id] == Outcome.Off), "the Animals heading off turns the 20 animal portrait sets off");
    }

    static IEnumerable<ChangeSet> Own(RunResult run) => run.Files.Sources.Where(f => f.Source == "meitou").SelectMany(f => f.ChangeSets);

    static void OwnSets(Checks t)
    {
        var run = Harness.Run(Harness.BaseGame());
        var own = Own(run).ToList();
        t.That(own.Count == 6 && own.All(s => run.Summary.Outcomes[s.Id] == Outcome.Applied) && run.Problem is null,
            $"the {own.Count} own sets apply on the base game", string.Join(", ", own.Select(s => $"{s.Id} {run.Summary.Outcomes[s.Id]}")));
        t.None(Verify.Sets(run, Outcome.Applied, expectNew: true).Where(b => b.StartsWith("meitou/", StringComparison.Ordinal)).ToList(),
            "each own edit holds its new value");
        t.That(own.All(s => s.Description.Length > 80), "each own set says what it fixes and why");

        var baseGame = Harness.BaseGame();
        t.That(new[] { KlrLeft, KlrRight }.All(id => baseGame.Find(id)!.GetString("description").Contains("it's", StringComparison.Ordinal)
            && !run.Data.Find(id)!.GetString("description").Contains("it's", StringComparison.Ordinal)),
            "both KLR Series Arm descriptions read \"its\" (the base game's say \"it's\")");
        t.That(run.Data.Find(GurglerHead)!.Name == "King Gurgler Head", "the Gurgler Head is named King Gurgler Head");
        t.That(run.Data.Find(SoldierDrone)!.GetString("description").StartsWith("Soldier drones created", StringComparison.Ordinal),
            "the South Hive soldier drone's description starts \"Soldier drones\"");
        var inherits = run.Data.Find(GuardShifts)!.GetReferences("inherits from").Select(r => r.TargetStringId).ToList();
        t.That(inherits.Contains(RescueAddon), $"Guard town shifts -base inherits UPK's rescue addon ({string.Join(", ", inherits)})");
        t.That(run.Data.Find("5008351-GuardsGiveAShit.mod") is not null, "GuardsGiveAShit's unused higher-priority package is added");
        t.That(Own(run).Where(s => s.Category == "AI").All(s => s.ProvidedBy?.SequenceEqual(["GuardsGiveAShit.mod"]) == true),
            "both AI sets defer to GuardsGiveAShit.mod");
    }

    /// <summary>
    /// The rule: each own set that edits a field, a name or a list entry is skipped when another mod changed that value first, and that mod's
    /// value stays.
    /// </summary>
    static void OtherModWins(Checks t)
    {
        var db = Harness.BaseGame();
        Harness.OtherMod(db, Scenarios.Change(db, KlrLeft, r => r.Strings["description"] = "Another mod's arm."));
        Harness.OtherMod(db, Scenarios.Change(db, SoldierDrone, r => r.Strings["description"] = "Another mod's drones."));
        Harness.OtherMod(db, Scenarios.Change(db, GurglerHead, r => { r.Name = "Another Head"; r.Flags = 3; }));
        Harness.OtherMod(db, Scenarios.Change(db, GuardShifts, r => r.References["inherits from"] = [new FcsReference(GgasAddon, 0, 0, 0)]));
        var run = Harness.Run(db);
        var own = Own(run).ToDictionary(s => s.Edits[0].Record, s => run.Summary.Outcomes[s.Id]);

        t.That(own[KlrLeft] == Outcome.Changed && run.Data.Find(KlrLeft)!.GetString("description") == "Another mod's arm.",
            $"KLR (left): skipped ({own[KlrLeft]}), the other mod's description stays");
        t.That(own[KlrRight] == Outcome.Applied, "KLR (right), which no mod changed, still applies (sets are independent)");
        t.That(own[SoldierDrone] == Outcome.Changed && run.Data.Find(SoldierDrone)!.GetString("description") == "Another mod's drones.",
            $"soldier drone: skipped ({own[SoldierDrone]}), the other mod's description stays");
        t.That(own[GurglerHead] == Outcome.Changed && run.Data.Find(GurglerHead)!.Name == "Another Head",
            $"Gurgler Head: skipped ({own[GurglerHead]}), the other mod's name stays");
        t.That(run.Log.Any(l => l.StartsWith("skipped meitou/", StringComparison.Ordinal)), "each skip is logged");
        t.That(run.Problem is null, "the merge check accepts the rest");
    }

    static List<ChangeSet> Provided(RunResult run, string mod) =>
        [.. run.Files.Sources.SelectMany(f => f.ChangeSets).Where(s => s.ProvidedBy?.Contains(mod) == true)];

    static void NoStandalone(Checks t)
    {
        var run = Harness.Run(Harness.BaseGame());
        foreach (string mod in new[] { "GuardsGiveAShit.mod", "Splints.mod" })
        {
            var sets = Provided(run, mod);
            var notApplied = sets.Where(s => run.Summary.Outcomes[s.Id] != Outcome.Applied).Select(s => $"{s.Id} {run.Summary.Outcomes[s.Id]}").ToList();
            t.That(sets.Count > 0 && notApplied.Count == 0, $"{mod} absent: its {sets.Count} sets apply (this mod provides them)",
                string.Join(", ", notApplied.Take(5)));
        }
        t.That(run.Summary.Count(Outcome.Provided) == 0 && !run.Log.Any(l => l.Contains("provided by")), "nothing is left out as provided");
    }

    /// <summary>
    /// Loads a standalone mod from the workshop as the game would, before this mod. Throws <see cref="MissingModException"/> when the mod is not
    /// installed (the scenario is then reported as skipped, not passed).
    /// </summary>
    internal static void LoadStandalone(GameDatabase db, string name)
    {
        var install = GameInstall.Locate()!;
        if (!LoadOrder.FindMods(install).TryGetValue(name, out string? path)) throw new MissingModException(name);
        db.Apply(FcsReader.ReadFile(path), name + ".mod");
    }

    static void WithGuardsGiveAShit(Checks t)
    {
        var db = Harness.BaseGame();
        LoadStandalone(db, "GuardsGiveAShit");
        var run = Harness.Run(db);
        var sets = Provided(run, "GuardsGiveAShit.mod");
        var wrong = sets.Where(s => run.Summary.Outcomes[s.Id] != Outcome.Provided).Select(s => s.Id).ToList();
        t.That(sets.Count == 11 && wrong.Count == 0, $"its {sets.Count} sets are left out as provided", string.Join(", ", wrong));
        t.That(sets.All(s => run.Log.Contains($"left out {s.Id}: provided by GuardsGiveAShit.mod in your load order.")),
            "each is logged: provided by GuardsGiveAShit.mod in your load order");
        t.That(run.Log.Any(l => l.Contains($"{sets.Count} provided by a mod in your load order")), "the summary counts them apart");
        t.That(run.Summary.Status().Contains($"provided by a mod in your load order {sets.Count}"), $"the status row counts them ({run.Summary.Status()})");
        t.That(run.Problem is null, "the merge check accepts the rest");

        var twice = new List<string>();
        foreach (var id in new[] { ShopAllDay, "2823-gamedata.base", "2824-gamedata.base", GuardShifts, "5216-gamedata.base" })
        {
            var inherits = run.Data.Find(id)!.GetReferences("inherits from").Select(r => r.TargetStringId).ToList();
            if (!inherits.Contains(GgasAddon) || inherits.Contains(RescueAddon)) twice.Add($"{id}: {string.Join(", ", inherits)}");
        }
        t.None(twice, "the guard and shop packages inherit GuardsGiveAShit's addon only, not UPK's copy too");
        var shared = run.Files.Sources.SelectMany(f => f.ChangeSets).Single(s => s.Id == "upk/gameplay/110-Unofficial Patches for Kenshi.mod/guards-give-a-shit-ai-en");
        t.That(run.Summary.Outcomes[shared.Id] == Outcome.Applied, "UPK's added AI records still apply (packages GuardsGiveAShit does not cover use them)");
        var other = run.Files.Sources.SelectMany(f => f.ChangeSets).Where(s => s.Requires?.Contains(shared.Id) == true && s.ProvidedBy is null)
            .Where(s => run.Summary.Outcomes[s.Id] != Outcome.Applied).Select(s => s.Id).ToList();
        t.None(other, "UPK's other guard sets still apply");
        var rest = run.Summary.Outcomes.Where(o => o.Value is Outcome.Changed or Outcome.Exists).Select(o => o.Key).ToList();
        t.None(rest, "no other set skips for GuardsGiveAShit's records");
    }

    static void WithSplints(Checks t)
    {
        var db = Harness.BaseGame();
        LoadStandalone(db, "Splints");
        var run = Harness.Run(db);
        var sets = Provided(run, "Splints.mod");
        var wrong = sets.Where(s => run.Summary.Outcomes[s.Id] != Outcome.Provided).Select(s => s.Id).ToList();
        // 0.2.0: UPK's 14 and the 6 of data/splints.json (decision 11a).
        t.That(sets.Count == 20 && wrong.Count == 0 && sets.Count(s => s.Source == "splints") == 6, $"its {sets.Count} sets are left out as provided", string.Join(", ", wrong));
        var split = run.Files.Sources.SelectMany(f => f.ChangeSets).Single(s => s.Id == "upk/gameplay/14472-rebirth.mod/guards-give-a-shit-ai-en");
        t.That(run.Summary.Outcomes[split.Id] == Outcome.Applied && split.Edits.All(e => e.Target != "377-Unofficial Patches for Kenshi.mod"),
            "the rest of a split set (14472's other goal) still applies");
        var doubled = sets.SelectMany(s => s.Edits).Where(e => run.Data.Find(e.Record)!.GetReferences(e.List!).Count(r =>
            r.TargetStringId is "377-Unofficial Patches for Kenshi.mod" or "10-Splints.mod") != 1).Select(e => e.Id).ToList();
        t.None(doubled, "each package Splints covers has one Splint goal per list, Splints' own");
        t.That(run.Problem is null, "the merge check accepts the rest");
    }

    static void NeedsProvided(Checks t)
    {
        var db = Harness.BaseGame();
        LoadStandalone(db, "GuardsGiveAShit");
        string provided = "upk/gameplay/3108-gamedata.base/guards-give-a-shit-ai-en";
        string needing = "meitou/text/57771-Newwworld.mod/typo";
        var run = Harness.Run(db, adjust: f => f.Sources.SelectMany(x => x.ChangeSets).Single(s => s.Id == needing).Requires = [provided]);
        t.That(run.Summary.Outcomes[provided] == Outcome.Provided && run.Summary.Outcomes[needing] == Outcome.NeedsSet,
            $"a set needing a provided set skips ({run.Summary.Outcomes[needing]}): its records are the standalone mod's, not this mod's");
        t.That(run.Log.Any(l => l.Contains(needing) && l.Contains("provided by a mod in your load order")), "the skip line names why");
    }

    static void OwnToggles(Checks t)
    {
        var off = Harness.Run(Harness.BaseGame(), new PatchSettings { Meitou = false });
        t.That(Own(off).All(s => off.Summary.Outcomes[s.Id] == Outcome.Off) && off.Data.Find(GurglerHead)!.Name == "Gurgler Head",
            "the source toggle off: all own sets off, base values kept");
        var text = Harness.Run(Harness.BaseGame(), new PatchSettings { MeitouText = false });
        t.That(Own(text).All(s => text.Summary.Outcomes[s.Id] == (s.Category == "Text" ? Outcome.Off : Outcome.Applied)),
            "the Text heading off: only the text sets are off");
        var ai = Harness.Run(Harness.BaseGame(), new PatchSettings { MeitouAi = false });
        t.That(Own(ai).All(s => ai.Summary.Outcomes[s.Id] == (s.Category == "AI" ? Outcome.Off : Outcome.Applied)),
            "the AI heading off: only the AI sets are off");

        var files = DataFiles.Load(Harness.ModFolder, _ => { });
        var presets = new Presets(files);
        var mine = PatchSettings.Toggles.Where(x => x.Source == "meitou").ToList();
        t.That(mine.Count == 3, "a source toggle and two heading toggles (0.2.0: the portraits heading is gone)");
        var helper = new Bisect(files).Headings(new PatchSettings());
        var heading = helper.Find(h => h.Key == nameof(PatchSettings.MeitouText));
        t.That(heading is { Sets.Count: > 0 }, $"the troubleshooting helper lists the Text heading ({heading?.Name}, {heading?.Sets.Count} sets)");
        foreach (string preset in new[] { Presets.FixesOnly, Presets.Balanced, Presets.Everything })
            t.That(mine.All(x => presets.Value(x, preset)), $"{preset}: the own sets (all fixes) are on");
    }

    static void NoEffect(Checks t)
    {
        var run = Harness.Run(Harness.BaseGame());
        var all = run.Files.Sources.SelectMany(f => f.ChangeSets).ToList();
        var marked = all.SelectMany(s => s.Edits).Where(e => e.NoEffect is not null).ToList();
        t.That(marked.Count == 11, $"{marked.Count} edits are marked as having no effect");
        var only = all.Where(Bisect.NoEffect).ToList();
        t.That(only.Count == 4 && only.All(s => run.Summary.Outcomes[s.Id] == Outcome.Applied),
            $"the {only.Count} sets holding only such edits still apply", string.Join(", ", only.Select(s => s.Id)));
        var bisect = new Bisect(run.Files);
        var units = bisect.Headings(new PatchSettings()).SelectMany(h => h.Sets).ToList();
        t.That(!units.Intersect(only).Any(), "the troubleshooting helper never counts them");
        var gameplay = bisect.SetsOf(new PatchSettings(), nameof(PatchSettings.UpkCharacters));
        t.That(!gameplay.Any(s => s.Id == "upk/characters/3988-gamedata.base/animals-that-spawn-in-ke"),
            "the Swamp Turtle's attack type set is never a step inside UPK Characters");
        t.That(run.Data.Find("3988-gamedata.base")!.GetInt("attack type") == Scenarios.NewInt(run, "upk", "3988-gamedata.base", "attack type"),
            "the turtle's attack type is still set as UPK does");
    }

    static void CrossSourceRequires(Checks t)
    {
        string folder = Path.Combine(Path.GetTempPath(), "kpfm-requires-" + Environment.ProcessId);
        Directory.CreateDirectory(Path.Combine(folder, "data"));
        try
        {
            File.Copy(Path.Combine(Harness.ModFolder, "data", "upk.json"), Path.Combine(folder, "data", "upk.json"), true);
            File.WriteAllText(Path.Combine(folder, "conflicts.json"), File.ReadAllText(Path.Combine(Harness.ModFolder, "conflicts.json")));
            string upkSet = "upk/gameplay/110-Unofficial Patches for Kenshi.mod/guards-give-a-shit-ai-en";
            Write(folder, "meitou", upkSet);
            Write(folder, "crunk", "meitou/x/1/a");
            var log = new List<string>();
            var files = DataFiles.Load(folder, log.Add);
            t.That(files.Sources.Any(f => f.Source == "meitou"), "a meitou set may require a set of an earlier source (UPK)");
            t.That(files.Sources.All(f => f.Source != "crunk") && log.Any(l => l.Contains("crunk.json") && l.Contains("not an earlier set")),
                "a crunk set requiring a meitou set (a later source) leaves its file out, logged");
        }
        finally
        {
            Directory.Delete(folder, true);
        }

        static void Write(string folder, string source, string requires) =>
            File.WriteAllText(Path.Combine(folder, "data", source + ".json"), System.Text.Json.JsonSerializer.Serialize(new DataFile
            {
                Source = source,
                ChangeSets = [new ChangeSet { Id = $"{source}/x/1/a", Source = source, Requires = [requires], Edits = [new Edit { Id = "e", Record = "1-x" }] }],
            }, Formats.Json));
    }

    static void ShidanCopies(Checks t)
    {
        var run = Harness.Run(Harness.BaseGame());
        var shidan = run.Files.Sources.Single(f => f.Source == "shidan").ChangeSets.SelectMany(s => s.Edits).ToList();
        string[] copies = ["Fixed Vanilla Raids.mod", "Multirace Bandits.mod", "stone camp traders.mod", "1531768-Shidan's Tweaks & Fixes.mod"];
        var naming = shidan.Where(e => copies.Any(c => e.Record.EndsWith(c, StringComparison.Ordinal) || e.Target?.EndsWith(c, StringComparison.Ordinal) == true
            || e.Content?.References.Any(r => r.Target.EndsWith(c, StringComparison.Ordinal)) == true)).Select(e => e.Id).ToList();
        t.None(naming, "no Shidan edit adds or names its copies");
        var campaigns = run.Data.Find("58229-Dialogue.mod")!.GetReferences("campaigns").Select(r => r.TargetStringId)
            .Where(id => id.Contains("Fixed Vanilla Raids") || id.Contains("Unofficial Patches")).ToList();
        t.That(campaigns.Order().SequenceEqual(["555-Unofficial Patches for Kenshi.mod", "556-Unofficial Patches for Kenshi.mod"]),
            $"the Anti-Slavers get the Tinfist raids once, UPK's ({string.Join(", ", campaigns)})");
        t.That(run.Data.Find("600-Unofficial Patches for Kenshi.mod") is not null && run.Data.Find("163-Unofficial Patches for Kenshi.mod") is not null,
            "UPK's copies, which other mods name, are added");
    }

    static void RepeatableWithStandalone(Checks t)
    {
        string Text(RunResult run) => string.Join("\n", run.First.Concat(run.Late).Select(r => $"{r.StringId}|{r.Name}|{r.Flags}|"
            + string.Join(",", r.References.SelectMany(l => l.Value.Select(x => $"{l.Key}:{x.TargetStringId}:{x.Value0}{x.Value1}{x.Value2}")))
            + string.Join(",", r.Strings.Select(s => $"{s.Key}={s.Value}"))));
        RunResult Once()
        {
            var db = Harness.BaseGame();
            LoadStandalone(db, "GuardsGiveAShit");
            LoadStandalone(db, "Splints");
            return Harness.Run(db);
        }
        var a = Once();
        var b = Once();
        t.That(a.Changes == b.Changes && Text(a) == Text(b) && a.Summary.Status() == b.Summary.Status(),
            $"same {a.Changes} changes and the same summary");
    }
}
