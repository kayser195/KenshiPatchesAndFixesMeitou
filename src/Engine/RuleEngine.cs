using KenshiPatchesAndFixesMeitou.Model;
using KenshiPatchesAndFixesMeitou.Rules;
using KenshiPatchesAndFixesMeitou.Settings;
using KenshiPatchesAndFixesMeitou.Troubleshoot;
using Meitou.Data;
using Meitou.Modding;

namespace KenshiPatchesAndFixesMeitou.Engine;

/// <summary>
/// The race rules (<see cref="RaceRules"/>) in the late data pass, once every mod's first pass and this mod's explicit edits are merged. Each rule's
/// entries are worked out on that data (<see cref="RacePlan"/>: add-if-absent, dialogue records in ordinal string id order). An explicit edit the
/// first pass held (<see cref="PatchEngine.Held"/>) is <b>replaced</b> when its rule makes the same entry: it is then made once, by the rule, and
/// follows the rule's toggle (off, the entry is not added at all); a held edit no rule makes is queued here as its set decided. Nothing is held,
/// replaced or added while an original source mod is loaded: it makes its own edits.
/// </summary>
public sealed class RuleEngine(ModDataContext context, PatchSettings settings, TroubleshootPlan plan, Action<string> log)
{
    /// <summary>
    /// Whether one of the original source mods is in <paramref name="data"/>'s load order.
    /// </summary>
    public static bool OriginalsLoaded(GameDatabase data) => Ui.OriginalMods.Loaded(data.Files).Count > 0;

    /// <summary>
    /// Runs each rule's change set of <paramref name="files"/>, settles the <paramref name="held"/> explicit edits, and records the outcomes in
    /// <paramref name="summary"/>: a rule switched off (by the player or the helper), skipped while an original is loaded, else applied with the
    /// entries it added (already present when none was missing); a source set whose every edit a rule makes is <see cref="Outcome.Replaced"/>.
    /// </summary>
    public void Run(DataFiles files, Summary summary, IReadOnlyList<HeldEdit> held)
    {
        var sets = files.Sources.Where(f => f.Source == RuleSets.Source).SelectMany(f => f.ChangeSets).ToList();
        var writer = new EditWriter(context);
        if (OriginalsLoaded(context.Data))
        {
            foreach (var set in sets) summary.Add(set, Off(set) is { } off ? off : Outcome.OriginalLoaded, 0);
            Queue(writer, held.Where(h => h.Applies).Select(h => h.Edit));
            log("race rules: an original source mod is loaded, so they add nothing.");
            return;
        }

        var racePlan = new RacePlan(context.Data);
        var made = new Dictionary<string, string>(StringComparer.Ordinal);
        int added = 0;
        foreach (var set in sets)
        {
            if (RuleSets.Rule(set.Id) is not { } rule) continue;

            var additions = racePlan.Additions(rule);
            foreach (var addition in additions) made.TryAdd(addition.Key, rule.SetId);
            if (Off(set) is { } off)
            {
                summary.Add(set, off);
                continue;
            }

            foreach (var addition in additions) writer.Write(RuleSets.Edit(rule, addition));
            summary.Add(set, additions.Count > 0 ? Outcome.Applied : Outcome.AlreadyPresent, additions.Count);
            log($"race rule {rule.Key}: {additions.Count} entries added.");
            added += additions.Count;
        }

        foreach (var h in held.Where(h => made.ContainsKey(EditKeys.Of(h.Edit)))) summary.ReplacedByRule[h.Edit.Id] = made[EditKeys.Of(h.Edit)];
        Queue(writer, held.Where(h => h.Applies && !made.ContainsKey(EditKeys.Of(h.Edit))).Select(h => h.Edit));
        foreach (var set in held.Select(h => h.Set).Distinct().Where(s => s.Edits.All(e => summary.ReplacedByRule.ContainsKey(e.Id))))
            summary.Reclassify(set, Outcome.Replaced);

        log($"race rules: {added} entries added in all; {summary.ReplacedByRule.Count} explicit edits are made by them instead.");
        log("after the race rules: " + summary.Lines().First());
    }

    /// <summary>
    /// The outcome of a switched-off rule (by the player, or by the helper), or null when it is on.
    /// </summary>
    Outcome? Off(Model.ChangeSet set)
    {
        if (settings.Includes(set) && !plan.SetsOff.Contains(set.Id)) return null;

        return plan.Original.Includes(set) ? Outcome.OffByHelper : Outcome.Off;
    }

    /// <summary>
    /// Queues held explicit edits whose entry is still missing, each entry once.
    /// </summary>
    void Queue(EditWriter writer, IEnumerable<Edit> edits)
    {
        var done = new HashSet<string>(StringComparer.Ordinal);
        foreach (var edit in edits)
        {
            if (!done.Add(EditKeys.Of(edit))) continue;
            if (context.Data.Find(edit.Record) is not { } record)
            {
                log($"{edit.Id}: record {edit.Record} ({edit.RecordName}) is gone in the late pass (removed by another mod?): not added.");
                continue;
            }

            if (RecordValues.Same(RecordValues.Reference(record, edit.List!, edit.Target!), edit.New)) continue;

            writer.Write(edit);
        }
    }
}
