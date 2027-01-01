using KenshiPatchesAndFixesMeitou.Engine;
using KenshiPatchesAndFixesMeitou.Model;
using KenshiPatchesAndFixesMeitou.Settings;
using KenshiPatchesAndFixesMeitou.Ui;
using Meitou.Content;
using Meitou.Data;
using Meitou.Data.Fcs;

namespace EngineTests;

/// <summary>
/// 0.2.0: the 29 small mods merged whole (data/&lt;key&gt;.json), their decided conflicts (split sets and built-on values against other installed
/// mods, decisions inside the data), Splints mapped onto the Unofficial Patches' task (11a), and this mod's own longer mercenary contracts. The
/// other mods are read from the install (read-only), as the game loads them before this one.
/// </summary>
static class SmallModScenarios
{
    /// <summary>
    /// The 29 sources in load order, with their .mod names (LoadOrder.FindMods keys).
    /// </summary>
    static readonly (string Source, string Mod)[] Small =
    [
        ("generalbalance", "General Balance Fixes"), ("weakenemies", "WeakEnemiesSquads"), ("hivesoldiers", "Viable Hive Soldier Drone"),
        ("armorcolors", "Vanilla Armor Colors"), ("crossbowmen", "Military Crossbowmen"), ("forgivingtoughness", "forgivingtoughness"),
        ("tradedisguised", "Trade While Disguised"), ("uniquerecruits", "Stronger Unique Recruits"), ("strongergates", "defensivegates"),
        ("splints", "Splints"), ("cheapcopper", "SlightlyHarderKenshi-Copper50"), ("sensibleslavers", "Sensible Slavers"),
        ("prisonercages", "Prisoner Cage Now!"), ("platejackets", "Plate Jackers are Equal"), ("moreskeletons", "More skeletons in bars"),
        ("antisneak", "CAI Anti-Sneak"), ("antiassassinate", "CAI Anti-Assassinate"), ("hardlabor", "Hard labor uses strength"),
        ("funcrossbows", "Crossbows are more interesting"), ("drinkablewater", "Drinkable Water"), ("usefulshoes", "shoes become useful"),
        ("shoppingecon", "shoppingecon"), ("purchasingpower", "NPCPurchasingPower"),
        ("econfood", "Economy and Food Rebalance with More Regional Pricing"), ("shopsmoreitems", "Shops have more items(Lite)"),
        ("pocketchange", "Pocket Change 3.0"), ("skeletonkits", "NPCs Have Skeleton Repair Kits"), ("letstalk", "Let's Talk"),
        ("profitableslavery", "Profitable Slavery"), ("nobleshoes", "Noble Hunter wear Footwear now"),
        ("noblesquads", "Noble Hunter wear Footwear now"), ("traderoutes", "Trade Prices"), ("foodforeveryone", "Food4Everyone"),
        ("backpacks", "Backpack Distribution"), ("gorillofur", "monkefurfix"),
    ];

    /// <summary>
    /// The external decisions: the user's number, the small mod, the other mod (FindMods key), split or built on, and the keys.
    /// </summary>
    static readonly (string Number, string Source, string Other, bool Split, int Keys)[] External =
    [
        ("1a", "econfood", "Trade Prices", false, 15), ("5a", "shopsmoreitems", "Trade Prices", false, 6),
        ("5a", "shopsmoreitems", "Shinobi Trader Expanded", false, 2), ("6b", "shoppingecon", "LivingWorld", true, 10),
        ("6b", "purchasingpower", "LivingWorld", true, 1), ("7a", "profitableslavery", "Dialogue Expanded", false, 3),
        ("9b", "crossbowmen", "LivingWorld", true, 4),
        ("16", "generalbalance", "LivingWorld", true, 3), ("16", "generalbalance", "Minor Faction Overhaul - Blood Raiders", true, 1),
        ("17a", "pocketchange", "Food4Everyone", false, 1), ("19b", "letstalk", "Dialogue Expanded", true, 17),
        ("19b", "weakenemies", "Cannibal_Expansion", true, 1), ("19b", "uniquerecruits", "RadiantFaces", true, 2),
        ("19b", "shopsmoreitems", "Minor Faction Overhaul - Black Dragon Ninjas", true, 1),
        ("19b", "shopsmoreitems", "New Weapons Dissemination Mod", true, 3),
    ];

    public static readonly (string Name, Action<Checks> Run)[] All =
    [
        ("small mods: every set applies on the base game; kinds and the Fixes only preset", AllApply),
        ("small mods: with each original loaded alone, its sets are already present (Splints: provided)", OriginalsPresent),
        ("small mods: split and built-on edits against the other installed mods (decisions 1a 5a 6b 7a 9b 16 17a 19b)", ExternalRules),
        ("small mods: the decisions inside the data name their numbers", InternalDecisions),
        ("Splints (11a): 12 entries on 6 packages point at the Unofficial Patches' task, no duplicate task", SplintsMapped),
        ("longer mercenary contracts: base options unchanged, new options at each menu's own rate", ContractsRate),
        ("the Warning row stays under 1,024 characters with all 29 originals and the three sources loaded", WarningFits),
        ("a record removal skips when another mod changed the record (Imprisonment and Forgotten Buildings)", RemovalKeepsOtherMods),
    ];

    static IEnumerable<ChangeSet> Of(RunResult run, string source) => run.Files.Sources.Where(f => f.Source == source).SelectMany(f => f.ChangeSets);

    static GameDatabase With(params string[] mods)
    {
        var db = Harness.BaseGame();
        foreach (string mod in mods) MeitouScenarios.LoadStandalone(db, mod);
        return db;
    }

    static void AllApply(Checks t)
    {
        var run = Harness.Run(Harness.BaseGame());
        foreach (var (source, _) in Small)
        {
            var sets = Of(run, source).ToList();
            // Already present: an earlier source makes the same change (the base run checks each such set holds its values); left out by a
            // decision: 2a gives Raw Meat's value to Economy and Food Rebalance.
            var bad = sets.Where(s => run.Summary.Outcomes[s.Id] is not (Outcome.Applied or Outcome.AlreadyPresent or Outcome.DecidedAway))
                .Select(s => $"{s.Id} {run.Summary.Outcomes[s.Id]}").ToList();
            int present = sets.Count(s => run.Summary.Outcomes[s.Id] == Outcome.AlreadyPresent), away = sets.Count(s => run.Summary.Outcomes[s.Id] == Outcome.DecidedAway);
            t.That(sets.Count > 0 && bad.Count == 0, $"{source}: its {sets.Count} sets apply ({present} already made identically by an earlier source, {away} left out by a decision)",
                string.Join(", ", bad.Take(4)));
        }
        t.That(run.Problem is null, "the merge check accepts everything");

        var kinds = Small.ToDictionary(s => s.Source, s => Of(run, s.Source).Select(c => c.Kind).Distinct().Single());
        t.That(kinds.Where(k => k.Value == Kinds.Fix).Select(k => k.Key).Order().SequenceEqual(["gorillofur", "nobleshoes", "splints"])
            && kinds.Where(k => k.Value == Kinds.Qol).Select(k => k.Key).Order().SequenceEqual(["armorcolors", "letstalk"]),
            "kinds as SmallModKinds says (0.2.2): Fix #28; QoL #25 #30; Balance the rest (#6 was fix, #1 #9 #15 quality of life in the data)");

        var files = DataFiles.Load(Harness.ModFolder, _ => { });
        var fixesOnly = PatchSettings.From(PatchSettings.Toggles.ToDictionary(x => x.Key, x => new Presets(files).Value(x, Presets.FixesOnly) ? "true" : "false"));
        var fixes = Harness.Run(Harness.BaseGame(), fixesOnly);
        t.That(Small.All(s => Of(fixes, s.Source).All(c => fixes.Summary.Outcomes[c.Id] == (c.Kind == Kinds.Fix ? Outcome.Applied : Outcome.Off))),
            "Fixes only: the fix mod mods (Splint Kits, the sandals, the fur) apply, the rest are off");
        var off = Harness.Run(Harness.BaseGame(), new PatchSettings { ShopsMoreItems = false });
        t.That(Of(off, "shopsmoreitems").All(s => off.Summary.Outcomes[s.Id] == Outcome.Off)
            && off.Files.Sources.Where(f => f.Source != "shopsmoreitems").SelectMany(f => f.ChangeSets).All(s => off.Summary.Outcomes[s.Id] != Outcome.Off),
            "one row off turns off that mod's sets only");
    }

    static void OriginalsPresent(Checks t)
    {
        foreach (var (source, mod) in Small)
        {
            var run = Harness.Run(With(mod));
            // Nothing applies twice: already present; a set adding a record skipped as existing (as with the compilations); a set left out by a
            // decision; Splints' left out as provided.
            // 0.2.3: hardlabor holds only the storage on the base game's jobs, which that mod leaves alone: its sets apply next to it.
            Outcome Want(ChangeSet s) => source == "hardlabor" ? Outcome.Applied : source == "splints" ? Outcome.Provided
                : s.Edits.Any(e => e.Op == EditOps.AddRecord) ? Outcome.Exists : Outcome.AlreadyPresent;
            var bad = Of(run, source).Where(s => run.Summary.Outcomes[s.Id] != Want(s) && run.Summary.Outcomes[s.Id] != Outcome.DecidedAway)
                .Select(s => $"{s.Id} {run.Summary.Outcomes[s.Id]}").ToList();
            t.That(bad.Count == 0 && run.Problem is null, source == "hardlabor" ? $"{mod}.mod loaded: the mine storage still applies (0.2.3)"
                : $"{mod}.mod loaded: none of {source}'s sets applies again", string.Join(", ", bad.Take(4)));
        }
    }

    static void ExternalRules(Checks t)
    {
        foreach (var group in External.GroupBy(x => x.Other))
        {
            var run = Harness.Run(With(group.Key));
            foreach (var (number, source, other, split, keys) in group)
            {
                var sets = Of(run, source).ToList();
                if (split)
                {
                    // The split edits: those whose current value is the other mod's, not this mod's (the sets holding them are skipped).
                    var skipped = sets.Where(s => run.Summary.Outcomes[s.Id] == Outcome.Changed).ToList();
                    var multi = skipped.Where(s => s.Edits.Count != 1).Select(s => s.Id).ToList();
                    t.That(skipped.Sum(s => s.Edits.Count) == keys && multi.Count == 0,
                        $"{number} {source} vs {other}.mod: {keys} edits skipped, each in a set of its own ({skipped.Sum(s => s.Edits.Count)})", string.Join(", ", multi));
                    var rest = sets.Except(skipped).Where(s => run.Summary.Outcomes[s.Id] is not (Outcome.Applied or Outcome.AlreadyPresent)).Select(s => $"{s.Id} {run.Summary.Outcomes[s.Id]}").ToList();
                    t.None(rest, $"{number}: the rest of {source} applies");
                }
                else
                {
                    var built = sets.SelectMany(s => s.Edits.Where(e => e.BuildsOn?.Any(b => b.Mod == other + ".mod") == true).Select(e => (s, e))).ToList();
                    var current = new CurrentData(run.Data);
                    var wrong = built.Where(x => run.Summary.Outcomes[x.s.Id] != Outcome.Applied || !RecordValues.Same(current.Of(x.e), x.e.New))
                        .Select(x => $"{x.e.Id} {run.Summary.Outcomes[x.s.Id]} {RecordValues.Text(current.Of(x.e))}").ToList();
                    t.That(built.Count == keys && wrong.Count == 0, $"{number} {source} vs {other}.mod: {keys} edits build on its value and apply ({built.Count})",
                        string.Join(", ", wrong.Take(4)));
                }
            }
        }

        // 8b: Backpack Distribution's backpack stays on the Slaver Caravan Boss; since 0.3.0 by a decision inside the data.
        var bd = Harness.Run(With("Backpack Distribution"));
        var boss = Of(bd, "profitableslavery").Single(s => bd.Summary.Outcomes[s.Id] == Outcome.DecidedAway);
        t.That(boss.Description.Contains("8b"), $"8b: {boss.Edits[0].RecordName.Trim()} keeps Backpack Distribution's backpack");
    }

    static void InternalDecisions(Checks t)
    {
        var files = DataFiles.Load(Harness.ModFolder, _ => { });
        var smallKeys = Small.Select(s => s.Source).ToHashSet();
        var mine = files.Conflicts.Conflicts.Where(c => c.Versions.Any(v => smallKeys.Contains(v.Source))).ToList();
        var counts = mine.GroupBy(c => c.DecisionNote?.Split(' ')[2] ?? "none").ToDictionary(g => g.Key, g => g.Count());
        t.That(counts.OrderBy(x => x.Key).SequenceEqual(new Dictionary<string, int> { ["10a"] = 1, ["14a"] = 6, ["15a"] = 1, ["2a"] = 1, ["3a"] = 3, ["4c"] = 19, ["N1"] = 1,
            ["0.3.0"] = 1, ["1a"] = 15, ["5a"] = 6, ["8b"] = 1, ["17a"] = 1 }.OrderBy(x => x.Key)),
            "56 conflicts with a small mod, each noting its decision (32 of 0.2.0; 0.3.0: 1a 15, 5a 6, 8b 1, 17a 1, the barman's kit 1)",
            string.Join(", ", counts.Select(x => $"{x.Key} {x.Value}")));
        t.That(mine.Where(c => c.DecisionNote!.Contains("4c")).All(c => c.Decision is "upk" or "crunk"), "4c: the 19 vendor entries go the compilations' way");
    }

    static void SplintsMapped(Checks t)
    {
        const string Task = "377-Unofficial Patches for Kenshi.mod";
        var run = Harness.Run(Harness.BaseGame());
        var sets = Of(run, "splints").ToList();
        var packages = sets.SelectMany(s => s.Edits).Select(e => e.Record).Distinct().ToList();
        t.That(sets.SelectMany(s => s.Edits).All(e => e.Target == Task) && sets.Sum(s => s.Edits.Count) == 12 && packages.Count == 6,
            "12 entries on 6 packages, all naming the Unofficial Patches' Splint task");
        t.That(run.Data.Records.Values.All(r => r.Type.ToString() != "AiTask" || !r.StringId.EndsWith("-Splints.mod", StringComparison.Ordinal)), "no Splints task record is added");
        t.That(packages.All(p => run.Data.Find(p)!.ReferenceLists.Any(l => run.Data.Find(p)!.GetReferences(l).Any(r => r.TargetStringId == Task))),
            "each of the 6 packages lists the task after the run");
        var with = Harness.Run(With("Splints"));
        t.That(Of(with, "splints").All(s => with.Summary.Outcomes[s.Id] == Outcome.Provided), "with Splints.mod loaded they are left out (it adds its own)");
    }

    static void ContractsRate(Checks t)
    {
        var baseDb = Harness.BaseGame();
        var run = Harness.Run(Harness.BaseGame());
        var sets = Of(run, "longercontracts").ToList();
        t.That(sets.Count == 8 && sets.All(s => run.Summary.Outcomes[s.Id] == Outcome.Applied && s.Kind == Kinds.Qol),
            "8 sets (one per hire menu, and the Unofficial Patches' fix on the two Dialogue.mod menus), applied, quality of life");

        // Every record the base game has is untouched but for new entries in the menus' line lists.
        var ownIds = sets.SelectMany(s => s.Edits).Where(e => e.Op == EditOps.AddRecord).Select(e => e.Record).ToHashSet();
        t.That(sets.SelectMany(s => s.Edits).All(e => e.Op == EditOps.AddRecord || (e.Op == EditOps.Reference && e.Expected.State == States.Absent
            && (e.List == "lines" || ownIds.Contains(e.Record)))), "they only add records, new entries to menu line lists, and entries on their own lines");

        var wrong = new List<string>();
        int options = 0;
        foreach (string menu in new[] { "5075-gamedata.base", "5469-gamedata.base", "44945-Dialogue.mod", "44784-Dialogue.mod", "5475-gamedata.base",
            "44946-Dialogue.mod", "44786-Dialogue.mod", "98468-__March 18.mod" })
        {
            var before = baseDb.Find(menu)!.GetReferences("lines").Select(r => r.TargetStringId).ToList();
            var after = run.Data.Find(menu)!.GetReferences("lines").Select(r => r.TargetStringId).ToList();
            if (!after.Take(before.Count).SequenceEqual(before)) wrong.Add($"{menu}: its base options changed or moved");
            var rates = new HashSet<int>();
            foreach (string id in after)
            {
                var line = run.Data.Find(id)!;
                var contract = line.GetReferences("AI contract").ToList();
                if (contract.Count == 0) continue;
                // The money effect (action 8); the Dialogue.mod menus' options also carry the Unofficial Patches' extra effect (action 28).
                var effects = line.GetReferences("effects").ToList();
                int hours = contract[0].Values.Value0, cond = line.GetReferences("conditions").Single().Values.Value0;
                int eff = effects.Single(r => run.Data.Find(r.TargetStringId)!.GetInt("action name") == 8).Values.Value0;
                var extra = effects.Where(r => run.Data.Find(r.TargetStringId)!.GetInt("action name") == 28).Select(r => r.Values.Value0).ToList();
                if (menu.EndsWith("-Dialogue.mod", StringComparison.Ordinal) != (extra.Count == 1 && extra[0] == 1))
                    wrong.Add($"{id}: the Unofficial Patches' extra effect {(extra.Count == 0 ? "missing" : "where the menu's options lack it")}");
                if (cond != eff) wrong.Add($"{id}: checks {cond}, takes {eff}");
                rates.Add(cond * 24 / hours);
                if (!before.Contains(id))
                {
                    options++;
                    if (hours > 16 * 24) wrong.Add($"{id}: {hours} hours");
                    if (run.Data.Find(line.GetReferences("conditions").Single().TargetStringId) is null) wrong.Add($"{id}: its condition is missing");
                }
                else
                {
                    var b = baseDb.Find(id)!;
                    if (b.GetReferences("conditions").Single().Values.Value0 != cond || b.GetReferences("AI contract").Single().Values.Value0 != hours)
                        wrong.Add($"{id}: a base option's price or length changed");
                }
            }
            if (rates.Count != 1) wrong.Add($"{menu}: rates {string.Join("/", rates)}");
        }
        t.None(wrong, "base options and prices unchanged; every option of a menu, old and new, costs the same per day");
        t.That(options == 28, $"28 new option entries on the 8 menu lines (21 options; the Dialogue.mod menus' 3 and 4 each on 2 lines) ({options})");

        var other = Harness.BaseGame();
        Harness.OtherMod(other, Scenarios.Change(other, "5475-gamedata.base", r => r.References["lines"] = [new FcsReference("5476-gamedata.base", 0, 0, 0)]));
        var changed = Harness.Run(other);
        t.That(Of(changed, "longercontracts").Count(s => changed.Summary.Outcomes[s.Id] == Outcome.Applied) == 8, "another mod trimming a menu's options does not stop the new ones");
    }

    static void WarningFits(Checks t)
    {
        string[] loaded = [.. OriginalMods.Files, .. Small.Select(s => FindFile(s.Mod)), "Fixed Farm Storage.mod", "cubic cubes.mod"];
        var warned = OriginalMods.Warned(loaded, new PatchSettings());
        string notice = OriginalMods.Notice(warned);
        // 0.2.3: Hard labor uses strength is no longer warned about (only its storage is carried).
        t.That(warned.Count == 37 && !warned.Contains("Hard labor uses strength.mod") && notice.Length <= OriginalMods.MaxNotice, $"37 mods warned about, the notice {notice.Length} characters", notice);
        t.That(notice.Contains("more (see the log)") || warned.All(notice.Contains), "the names that do not fit are counted, the log names each");
        t.That(OriginalMods.Warned(loaded, new PatchSettings { ShopsMoreItems = false }).Count == 36, "a small mod whose row is off is not warned about");
        t.That(OriginalMods.Notice(["Profitable Slavery.mod"]).Contains("Backpack Distribution"), "Profitable Slavery's warning says what changes without it (8b)");
    }

    // 0.2.1: an original that is not installed (unsubscribed after merging) skips the scenario, as the other scenarios do, instead of throwing.
    static string FindFile(string stem) =>
        Path.GetFileName(LoadOrder.FindMods(GameInstall.Locate()!).TryGetValue(stem, out var path) ? path : throw new MissingModException(stem));

    /// <summary>
    /// 0.2.0: a record removal applies only while the record holds no other mod's change. Prisoner Cage Now! removes the research
    /// 'Imprisonment' (2793); Forgotten Buildings adds its buildings to it, and with Prisoner Cage loaded before it the game keeps a record holding
    /// just those entries. Either way this mod's removal skips (logged) and the entries stay. A hand-made mod's entry on another removed record
    /// does the same; on the base game (AllApply) every removal applies.
    /// </summary>
    static void RemovalKeepsOtherMods(Checks t)
    {
        const string Imprisonment = "2793-gamedata.base";
        var set = DataFiles.Load(Harness.ModFolder, _ => { }).Sources.Single(f => f.Source == "prisonercages").ChangeSets
            .Single(s => s.Edits.Any(e => e.Op == EditOps.RemoveRecord && e.Record == Imprisonment));

        foreach (var mods in new[] { new[] { "Forgotten Buildings" }, ["Prisoner Cage Now!", "Forgotten Buildings"] })
        {
            var db = With(mods);
            var fb = db.Find(Imprisonment)!.GetReferences("enable buildings").Select(r => r.TargetStringId).Where(x => x.Contains("Forgotten Buildings")).ToList();
            var run = Harness.Run(db);
            var after = run.Data.Find(Imprisonment);
            t.That(run.Summary.Outcomes[set.Id] == Outcome.Changed && after is not null && fb.Count > 0
                && fb.All(x => after.GetReferences("enable buildings").Any(r => r.TargetStringId == x))
                && run.Log.Any(l => l.StartsWith($"skipped {set.Id}", StringComparison.Ordinal) && l.Contains("Forgotten Buildings.mod")),
                $"with {string.Join(" then ", mods)}: Imprisonment is kept with Forgotten Buildings' {fb.Count} entries; the skip names the mod");
        }

        var removal = DataFiles.Load(Harness.ModFolder, _ => { }).Sources.Where(f => f.Source == "upk").SelectMany(f => f.ChangeSets)
            .First(s => s.Edits.Count == 1 && s.Edits[0].Op == EditOps.RemoveRecord);
        string id = removal.Edits[0].Record;
        var other = Harness.BaseGame();
        Harness.OtherMod(other, Scenarios.Change(other, id, r => r.Strings["mine"] = "kept"));
        var changed = Harness.Run(other);
        t.That(changed.Summary.Outcomes[removal.Id] == Outcome.Changed && changed.Data.Find(id)?.GetString("mine") == "kept",
            $"{removal.Id}: a record another mod changed is not removed");
    }
}
