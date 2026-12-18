using KenshiPatchesAndFixesMeitou;
using KenshiPatchesAndFixesMeitou.Engine;
using KenshiPatchesAndFixesMeitou.Model;
using KenshiPatchesAndFixesMeitou.Rules;
using KenshiPatchesAndFixesMeitou.Settings;
using KenshiPatchesAndFixesMeitou.Troubleshoot;
using Meitou.Content;
using Meitou.Data;
using Meitou.Data.Fcs;
using Meitou.Modding;

namespace EngineTests;

/// <summary>
/// The race rules (<see cref="RaceRules"/>): what they make on the base game, what they leave alone, and how they follow toggles, originals and
/// repeated runs.
/// </summary>
static class RuleScenarios
{
    /// <summary>
    /// Every scenario by name.
    /// </summary>
    public static readonly (string Name, Action<Checks> Run)[] All =
    [
        ("race rules: every explicit edit they replace is made by them, once", Reproduce),
        ("race rules: nothing in the exclusion lists is touched", Exclusions),
        ("race rules: other mods' excluded lines stay untouched when those mods are loaded", OtherModExclusions),
        ("race rules: Dialogue Expanded's and Surgical Limb Removal's speaker lines, with the real mods loaded", SpeakerGates),
        ("race rules: nothing when an original mod is loaded", Originals),
        ("race rules: repeatable and idempotent", Repeatable),
        ("race rules: toggles, presets and the troubleshooting helper", Toggles),
    ];

    #region Scenarios

    /// <summary>
    /// On the base game every explicit edit a rule replaces holds its new value after both passes; the first pass queues none of them (so each is
    /// made once, by the late pass); and the rules add no entry no source adds. The late pass also runs through <c>PatchesMod</c>'s interface.
    /// </summary>
    static void Reproduce(Checks t)
    {
        var baseGame = Harness.BaseGame();
        var run = Harness.Run(Harness.BaseGame());
        var explicitEdits = Explicit(run);
        var current = new CurrentData(run.Data);

        t.That(run.Problem is null, "both passes' changes pass the merge check", run.Problem ?? "");
        t.That(run.Summary.ReplacedByRule.Count > 0, $"{run.Summary.ReplacedByRule.Count} explicit edits are made by the rules instead");
        var wrong = run.Summary.ReplacedByRule.Keys.Select(id => explicitEdits[id])
            .Where(e => !RecordValues.Same(current.Of(e), e.New))
            .Select(e => $"{e.Id}: {RecordValues.Text(current.Of(e))}")
            .ToList();
        t.None(wrong, "every replaced explicit edit holds its new value after the late pass");

        var keys = run.Summary.ReplacedByRule.Keys.Select(id => EditKeys.Of(explicitEdits[id])).ToHashSet(StringComparer.Ordinal);
        var twice = Entries(run.First).Where(keys.Contains).ToList();
        t.None(twice, "the first pass queues none of them: each is added once, by its rule");
        var late = Entries(run.Late).ToList();
        var stay = explicitEdits.Values
            .Where(e => RuleSets.Covering(e) is not null && !run.Summary.ReplacedByRule.ContainsKey(e.Id) && !run.Summary.LeftOutByDecision.Contains(e.Id))
            .Where(e => run.Summary.Outcomes[SetOf(run, e).Id] == Outcome.Applied)
            .Select(EditKeys.Of).ToHashSet(StringComparer.Ordinal);
        t.That(late.ToHashSet(StringComparer.Ordinal).SetEquals(keys.Union(stay)) && late.Count == keys.Union(stay).Count(),
            $"the late pass adds exactly those {keys.Count} entries and the {stay.Count} held explicit ones no rule makes, each once ({late.Count} added)");

        var overlaid = Harness.BaseGame();
        DataLint.ExplicitOverlay.Apply(overlaid, run.Files.Sources);
        var reportPlan = new RacePlan(overlaid);
        var planned = RaceRules.All.SelectMany(r => reportPlan.Additions(r)).Select(a => a.Key).ToHashSet(StringComparer.Ordinal);
        t.That(planned.SetEquals(keys), $"the report's plan (reports/race-rules.md) names exactly the replaced entries ({planned.Count})",
            string.Join("\n       ", planned.Except(keys).Concat(keys.Except(planned).Select(k => "not planned: " + k)).Take(8)));

        var old = Harness.Run(Harness.BaseGame(), rules: false);
        var withRules = RuleEntries(run.Data).ToHashSet(StringComparer.Ordinal);
        var without = RuleEntries(old.Data).ToHashSet(StringComparer.Ordinal);
        t.That(withRules.SetEquals(without), $"the rules' races end up in the same {withRules.Count} filter entries as with every edit explicit",
            string.Join("\n       ", withRules.Except(without).Select(k => "extra: " + k).Concat(without.Except(withRules).Select(k => "missing: " + k)).Take(8)));

        var fromSources = explicitEdits.Values.Where(RuleSets.Adds).Select(EditKeys.Of).ToHashSet(StringComparer.Ordinal);
        var beyond = RuleEntries(run.Data).Where(k => !Has(baseGame, k) && !fromSources.Contains(k)).ToList();
        t.None(beyond, "the rules add no race entry that no source mod adds");

        foreach (var rule in RaceRules.All)
        {
            int edits = run.Summary.ReplacedByRule.Count(r => r.Value == rule.SetId);
            int added = keys.Count(k => rule.Pairs.Any(p => k.EndsWith("|" + p.To, StringComparison.Ordinal))
                && rule.Lists.Any(l => k.Contains("|ref|" + l + "|", StringComparison.Ordinal)));
            t.That(run.Summary.Outcomes[rule.SetId] == Outcome.Applied && added > 0,
                $"{rule.Key}: applied, {added} entries added, replacing {edits} explicit edits");
        }

        var map = typeof(PatchesMod).GetInterfaceMap(typeof(IModDataPhase));
        int late2 = Array.FindIndex(map.InterfaceMethods, m => m.Name == nameof(IModDataPhase.EditLateData));
        t.That(late2 >= 0 && map.TargetMethods[late2].DeclaringType == typeof(PatchesMod), "PatchesMod implements IModDataPhase.EditLateData");
    }

    /// <summary>
    /// Every exclusion names a dialogue record of the base game (those of <see cref="RaceRules.OtherMod"/>: a record of another mod, not the base
    /// game's); the late pass writes no entry of a rule to a record that rule excludes (the
    /// listed records and, for a tree, every line under them); and after both passes those records hold no entry of the rule's races beyond the
    /// base game's and the explicit edits the rules do not replace.
    /// </summary>
    static void Exclusions(Checks t)
    {
        var baseGame = Harness.BaseGame();
        var plan = new RacePlan(baseGame);
        var missing = RaceRules.All.SelectMany(r => r.Exclusions)
            .Where(e => e.Why != RaceRules.OtherMod && baseGame.Find(e.Record) is not { Type: FcsRecordType.Dialogue or FcsRecordType.DialogueLine })
            .Select(e => e.Record).Distinct().ToList();
        t.None(missing, $"every exclusion names a base-game dialogue or line ({RaceRules.All.Sum(r => r.Exclusions.Length)} entries)");
        var notOther = RaceRules.All.SelectMany(r => r.Exclusions)
            .Where(e => e.Why == RaceRules.OtherMod && (baseGame.Find(e.Record) is not null || LoadOrder.BaseFiles.Contains(e.Record[(e.Record.IndexOf('-') + 1)..])))
            .Select(e => e.Record).Distinct().ToList();
        t.None(notOther, $"every exclusion of another mod's line ({RaceRules.All.SelectMany(r => r.Exclusions).Where(e => e.Why == RaceRules.OtherMod).Select(e => e.Record).Distinct().Count()} lines) names a record of a Workshop mod, not the base game's");

        var run = Harness.Run(Harness.BaseGame());
        var explicitEdits = Explicit(run);
        var kept = explicitEdits.Values.Where(e => RuleSets.Adds(e) && !run.Summary.ReplacedByRule.ContainsKey(e.Id))
            .Select(EditKeys.Of).ToHashSet(StringComparer.Ordinal);
        var lateKeys = Entries(run.Late).ToHashSet(StringComparer.Ordinal);
        var dialogue = baseGame.Records.Values.Where(r => r.Type is FcsRecordType.Dialogue or FcsRecordType.DialogueLine)
            .Select(r => r.StringId).Order(StringComparer.Ordinal).ToList();
        foreach (var rule in RaceRules.All)
        {
            var excluded = dialogue.Where(id => plan.Excluded(rule, id)).ToList();
            var keys = excluded.SelectMany(id => rule.Lists.SelectMany(l => rule.Pairs.Select(p => EditKeys.Reference(id, l, p.To)))).ToList();
            var written = keys.Where(k => lateKeys.Contains(k) && !kept.Contains(k)).ToList();
            var touched = keys.Where(k => Has(run.Data, k) && !Has(baseGame, k) && !kept.Contains(k)).ToList();
            t.That(written.Count == 0 && touched.Count == 0,
                $"{rule.Key}: {rule.Exclusions.Length} exclusions reach {excluded.Count} records; none gains a rule entry",
                string.Join("\n       ", written.Concat(touched).Take(5)));
        }
    }

    /// <summary>
    /// The exclusions of other mods' lines (<see cref="RaceRules.OtherMod"/>), planted in the base game as those mods add them: each excluded line
    /// naming its rule's western race gains no entry of that rule, nor (for a tree) a line under it; a control line of the same shape does.
    /// </summary>
    static void OtherModExclusions(Checks t)
    {
        var db = Harness.BaseGame();
        var planted = new List<(RaceRule Rule, Exclusion Exclusion, string Child)>();
        int n = 0;
        foreach (var rule in RaceRules.All)
        {
            var pair = rule.Pairs[0];
            string list = rule.Lists[0];
            foreach (var e in rule.Exclusions.Where(e => e.Why == RaceRules.OtherMod))
            {
                string child = $"{900000 + n++}-planted child.mod";
                Plant(db, child, list, pair.From, null);
                Plant(db, e.Record, list, pair.From, child);
                planted.Add((rule, e, child));
            }
            Plant(db, $"{900000 + n++}-planted control {rule.Key}.mod", list, pair.From, null);
        }

        var plan = new RacePlan(db);
        foreach (var rule in RaceRules.All)
        {
            var added = plan.Additions(rule).Select(a => a.Record).ToHashSet(StringComparer.Ordinal);
            var mine = planted.Where(p => p.Rule == rule).ToList();
            var reached = mine.Where(p => added.Contains(p.Exclusion.Record)).Select(p => p.Exclusion.Record)
                .Concat(mine.Where(p => p.Exclusion.Scope == ExclusionScope.Tree && added.Contains(p.Child)).Select(p => p.Child + " under " + p.Exclusion.Record))
                .ToList();
            bool control = added.Any(r => r.Contains($"planted control {rule.Key}.mod", StringComparison.Ordinal));
            t.That(reached.Count == 0 && control,
                $"{rule.Key}: {mine.Count} other mods' lines excluded ({mine.Count(p => p.Exclusion.Scope == ExclusionScope.Tree)} as trees), the control line still gains its entry",
                string.Join("\n       ", reached.Take(5)));
        }
    }

    /// <summary>
    /// The two empty speaker lines excluded from both princes' <c>my race</c> rules, with Dialogue Expanded's and Surgical Limb Removal's own files
    /// merged over the base game (when installed). Each names Hive Prince in <c>my race</c>, so the rules would reach it. Surgical Limb Removal's
    /// gains neither prince. On the base game's Misc biome entry line (which Dialogue Expanded lists without changing its races) no rule makes an
    /// entry: UPK's and Shidan's own edits adding the South Hive and Deadhive Prince there are not replaced and make them. Dialogue Expanded's
    /// "Hey now brother, have you been exiled?" and "Stand THE FUCK still. It's watching us." are still said to the Hive Queen.
    /// </summary>
    static void SpeakerGates(Checks t)
    {
        var install = GameInstall.Locate()!;
        var mods = LoadOrder.FindMods(install);
        (string Mod, string Line)[] gates = [("Dialogue Expanded", "96962-Dialogue.mod"), ("Surgical Limb Removal", "5007563-Surgical Limb Removal.mod")];
        var absent = gates.Where(g => !mods.ContainsKey(g.Mod)).Select(g => g.Mod).ToList();
        if (absent.Count > 0)
        {
            Console.WriteLine($"  (not run: {string.Join(", ", absent)} not installed)");
            return;
        }

        var db = Harness.BaseGame();
        foreach (var (mod, _) in gates) db.Apply(FcsReader.ReadFile(mods[mod]), mod + ".mod");
        var princes = RaceRules.All.Where(r => r.Key is "SouthHivePrinceMyRace" or "DeadhivePrinceMyRace").ToList();
        string hivePrince = princes[0].Pairs[0].From;
        foreach (var (mod, line) in gates)
        {
            var record = db.Find(line);
            t.That(record is not null && record.GetReferences("my race").Any(r => r.TargetStringId == hivePrince) && princes.All(p => new RacePlan(db).Excluded(p, line)),
                $"{mod}: {line} names Hive Prince in 'my race' with the mod loaded, and both princes' 'my race' rules exclude it");
        }

        var run = Harness.Run(db);
        var late = Entries(run.Late).ToHashSet(StringComparer.Ordinal);
        string slr = gates[1].Line;
        var gained = princes.Select(p => EditKeys.Reference(slr, "my race", p.Pairs[0].To)).Where(k => late.Contains(k) || Has(run.Data, k)).ToList();
        t.None(gained, "Surgical Limb Removal's speaker line gains neither the South Hive nor the Deadhive Prince");

        string misc = gates[0].Line;
        var own = Explicit(run).Values.Where(e => e.Record == misc && e.List == "my race" && princes.Any(p => p.Pairs[0].To == e.Target)).ToList();
        var replaced = own.Where(e => run.Summary.ReplacedByRule.ContainsKey(e.Id)).Select(e => e.Id).ToList();
        var present = princes.All(p => Has(run.Data, EditKeys.Reference(misc, "my race", p.Pairs[0].To)));
        t.That(own.Count == 3 && replaced.Count == 0 && present,
            $"Misc biome entry's speaker line: no rule replaces UPK's and Shidan's {own.Count} edits there; they add both princes themselves",
            string.Join(", ", replaced));

        string queen = RaceRules.All.First(r => r.Key == "HiveQueenTargetRace").Pairs[0].To;
        foreach (string text in new[] { "Hey now brother, have you been exiled?", "Stand THE FUCK still. It's watching us." })
        {
            var lines = db.Records.Values.Where(r => r.Type == FcsRecordType.DialogueLine && (r.GetString("text0") ?? "").Contains(text, StringComparison.Ordinal))
                .Select(r => r.StringId).ToList();
            t.That(lines.Count > 0 && lines.All(id => late.Contains(EditKeys.Reference(id, "target race", queen))),
                $"Dialogue Expanded's \"{text}\" is still said to the Hive Queen ({lines.Count} line(s))");
        }
    }

    /// <summary>
    /// Adds a dialogue line naming <paramref name="race"/> in <paramref name="list"/>, with <paramref name="child"/> under it when given.
    /// </summary>
    static void Plant(GameDatabase db, string id, string list, string race, string? child)
    {
        var line = new FcsRecord { StringId = id, RecordType = FcsRecordType.DialogueLine, Name = "planted" };
        line.References[list] = [new FcsReference(race, 0, 0, 0)];
        if (child is not null) line.References["lines"] = [new FcsReference(child, 0, 0, 0)];
        db.Change(line, "planted.mod");
    }

    /// <summary>
    /// With an original mod merged first (each alone, then all three), no explicit edit is replaced, every rule is skipped as
    /// <see cref="Outcome.OriginalLoaded"/> and the late pass queues nothing.
    /// </summary>
    static void Originals(Checks t)
    {
        foreach (var original in Scenarios.Originals)
        {
            var db = Harness.BaseGame();
            Scenarios.Load(db, original);
            Check(t, original.Source, Harness.Run(db));
        }

        var all = Harness.BaseGame();
        foreach (var original in Scenarios.Originals) Scenarios.Load(all, original);
        Check(t, "all three", Harness.Run(all));

        static void Check(Checks t, string what, RunResult run)
        {
            bool skipped = RaceRules.All.All(r => run.Summary.Outcomes[r.SetId] == Outcome.OriginalLoaded);
            t.That(run.Summary.ReplacedByRule.Count == 0 && skipped && run.Late.Count == 0 && run.Problem is null,
                $"{what} loaded: nothing replaced, every rule skipped, the late pass queues nothing ({run.Late.Count} changes)");
        }
    }

    /// <summary>
    /// Two runs on fresh data make the same late changes in the same order; the plan visits records in ordinal id order; a second plan on the
    /// merged data adds nothing.
    /// </summary>
    static void Repeatable(Checks t)
    {
        var a = Harness.Run(Harness.BaseGame());
        var b = Harness.Run(Harness.BaseGame());
        t.That(Entries(a.Late).SequenceEqual(Entries(b.Late)) && a.Late.Select(r => r.StringId).SequenceEqual(b.Late.Select(r => r.StringId))
            && a.Summary.ReplacedByRule.OrderBy(x => x.Key, StringComparer.Ordinal).SequenceEqual(b.Summary.ReplacedByRule.OrderBy(x => x.Key, StringComparer.Ordinal)),
            $"the same {a.Late.Count} late change records, entries and replaced edits both times");

        var plan = new RacePlan(Harness.BaseGame());
        foreach (var rule in RaceRules.All)
        {
            var records = plan.Additions(rule).Select(x => x.Record).ToList();
            t.That(records.SequenceEqual(records.Order(StringComparer.Ordinal)), $"{rule.Key}: records visited in ordinal string id order");
        }

        var again = new RacePlan(a.Data);
        int more = RaceRules.All.Sum(r => again.Additions(r).Count);
        t.That(more == 0, $"run again on the merged data, the rules add nothing ({more})");
    }

    /// <summary>
    /// Each rule's toggle switches off exactly its set and the entries it makes (the explicit edits it replaces stay out too, so the base value
    /// holds), the others still apply; the source toggle and the Fixes kind switch them all off; every preset keeps them; the helper lists each
    /// rule as a heading with its weight and text.
    /// </summary>
    static void Toggles(Checks t)
    {
        var baseRun = Harness.Run(Harness.BaseGame());
        var explicitEdits = Explicit(baseRun);
        foreach (var rule in RaceRules.All)
        {
            var settings = new PatchSettings();
            settings.Set("Rule" + rule.Key, false);
            var run = Harness.Run(Harness.BaseGame(), settings);
            var current = new CurrentData(run.Data);
            var mine = run.Summary.ReplacedByRule.Where(r => r.Value == rule.SetId).Select(r => explicitEdits[r.Key]).ToList();
            var added = mine.Where(e => !RecordValues.Same(current.Of(e), e.Expected)).Select(e => e.Id).ToList();
            bool othersOn = RaceRules.All.Where(r => r != rule).All(r => run.Summary.Outcomes[r.SetId] == Outcome.Applied);
            t.That(run.Summary.Outcomes[rule.SetId] == Outcome.Off && added.Count == 0 && othersOn && mine.Count > 0 && run.Problem is null,
                $"{rule.Key} off: its set is off, none of its {mine.Count} replaced entries is added, the other rules apply",
                string.Join(", ", added.Take(5)));
        }

        var none = Harness.Run(Harness.BaseGame(), new PatchSettings { RaceRules = false });
        var noneCurrent = new CurrentData(none.Data);
        var stillAdded = none.Summary.ReplacedByRule.Keys.Select(id => explicitEdits[id])
            .Where(e => !RecordValues.Same(noneCurrent.Of(e), e.Expected)).ToList();
        var heldKept = explicitEdits.Values.Where(e => RuleSets.Covering(e) is not null && !none.Summary.ReplacedByRule.ContainsKey(e.Id))
            .Select(EditKeys.Of).ToHashSet(StringComparer.Ordinal);
        var ruleMade = Entries(none.Late).Where(k => !heldKept.Contains(k)).ToList();
        t.That(RaceRules.All.All(r => none.Summary.Outcomes[r.SetId] == Outcome.Off) && ruleMade.Count == 0 && stillAdded.Count == 0,
            $"Race rules off: every rule is off, the late pass queues only the {Entries(none.Late).Count()} held explicit entries no rule makes, "
            + "and no replaced entry is added", string.Join(", ", ruleMade.Take(5)));
        t.None(Scenarios.OffKeepsBase(none), "Race rules off: every switched-off set keeps the base values");

        var fixesOff = Harness.Run(Harness.BaseGame(), new PatchSettings { Fixes = false });
        t.That(RaceRules.All.All(r => fixesOff.Summary.Outcomes[r.SetId] == Outcome.Off), "Fixes off: the rules (fixes) are off");

        var upkShidanOff = Harness.Run(Harness.BaseGame(), new PatchSettings { Upk = false, Shidan = false });
        var current2 = new CurrentData(upkShidanOff.Data);
        var made = upkShidanOff.Summary.ReplacedByRule.Keys.Select(id => explicitEdits[id]).Count(e => RecordValues.Same(current2.Of(e), e.New));
        t.That(made == upkShidanOff.Summary.ReplacedByRule.Count && made > 0,
            $"UPK and Shidan off, rules on: the rules still make the {made} entries (they follow the rules' toggles)");

        var files = DataFiles.Load(Harness.ModFolder, _ => { });
        var presets = new Presets(files);
        var ruleToggles = PatchSettings.Toggles.Where(x => x.Source == RuleSets.Source).ToList();
        t.That(ruleToggles.Count == RaceRules.All.Count + 1 && RaceRules.All.All(r => PatchSettings.HeadingKey(RuleSets.Source, r.Heading) == "Rule" + r.Key),
            $"a source toggle and one toggle per rule ({ruleToggles.Count})");
        foreach (string preset in new[] { Presets.FixesOnly, Presets.Balanced, Presets.Everything })
            t.That(ruleToggles.All(x => presets.Value(x, preset)), $"{preset}: every race rule toggle is on");

        var headings = new Bisect(files).Headings(new PatchSettings()).Where(h => h.Key.StartsWith("Rule", StringComparison.Ordinal)).ToList();
        t.That(headings.Count == RaceRules.All.Count && headings.All(h => h.Edits > 0 && h.Name.StartsWith(RuleSets.SourceName + ": ", StringComparison.Ordinal)),
            $"the helper lists the {headings.Count} rules as headings: {string.Join("; ", headings.Select(h => $"{h.Name} ({h.Edits})"))}");
        t.That(Bisect.Describe(new Bisect(files).Find(RaceRules.All[0].SetId)).Contains("gains or changes", StringComparison.Ordinal),
            "the helper describes a rule's set by the entries it covers");
    }

    #endregion

    #region Helpers

    /// <summary>
    /// The source change set holding <paramref name="edit"/>.
    /// </summary>
    static ChangeSet SetOf(RunResult run, Edit edit) =>
        run.Files.Sources.SelectMany(f => f.ChangeSets).First(s => s.Source != RuleSets.Source && s.Edits.Contains(edit));

    /// <summary>
    /// Every explicit edit of the source mods' data, by id.
    /// </summary>
    static Dictionary<string, Edit> Explicit(RunResult run) => run.Files.Sources.Where(f => f.Source != RuleSets.Source)
        .SelectMany(f => f.ChangeSets).SelectMany(s => s.Edits).ToDictionary(e => e.Id, StringComparer.Ordinal);

    /// <summary>
    /// The race filter entries (as edit keys) that <paramref name="changes"/> add, in their order.
    /// </summary>
    static IEnumerable<string> Entries(IEnumerable<FcsRecord> changes)
    {
        foreach (var record in changes)
        {
            foreach (var (list, entries) in record.References)
            {
                if (list is not ("my race" or "target race")) continue;

                foreach (var e in entries.Where(e => !e.IsRemoved)) yield return EditKeys.Reference(record.StringId, list, e.TargetStringId);
            }
        }
    }

    /// <summary>
    /// Every entry of a rule's race in a rule's list in <paramref name="db"/>, as edit keys.
    /// </summary>
    static IEnumerable<string> RuleEntries(GameDatabase db)
    {
        foreach (var r in db.Records.Values.Where(r => r.Type is FcsRecordType.Dialogue or FcsRecordType.DialogueLine))
        {
            foreach (var rule in RaceRules.All)
            {
                foreach (string list in rule.Lists)
                {
                    foreach (var pair in rule.Pairs.Where(p => r.GetReferences(list).Any(x => x.TargetStringId == p.To)))
                        yield return EditKeys.Reference(r.StringId, list, pair.To);
                }
            }
        }
    }

    /// <summary>
    /// Whether the entry of edit key <paramref name="key"/> (<c>record|ref|list|target</c>) is in <paramref name="db"/>.
    /// </summary>
    static bool Has(GameDatabase db, string key)
    {
        string[] p = key.Split('|');
        return db.Find(p[0]) is { } r && r.GetReferences(p[2]).Any(x => x.TargetStringId == p[3]);
    }

    #endregion
}
