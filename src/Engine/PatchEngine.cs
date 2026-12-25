using KenshiPatchesAndFixesMeitou.Model;
using KenshiPatchesAndFixesMeitou.Rules;
using KenshiPatchesAndFixesMeitou.Settings;
using KenshiPatchesAndFixesMeitou.Troubleshoot;
using Meitou.Modding;

namespace KenshiPatchesAndFixesMeitou.Engine;

/// <summary>
/// Applies the data files' change sets in the data phase, each all or nothing: a set runs only while its source, kind and heading are switched on,
/// no standalone mod in the load order provides it (<see cref="ChangeSet.ProvidedBy"/>), each set it requires (<see cref="ChangeSet.Requires"/>) left its records in the data, and no edit of it sits in an undecided conflict; then every edit's current value is checked against the base game's, and the set is applied
/// when all match (or already hold the new value), else skipped with one log line. While the troubleshooting helper runs, a set it turns off (a
/// heading toggle, or a set inside a heading) counts apart from those the player switched off. With <paramref name="holdRuleEdits"/>, an edit that
/// adds an entry a race rule covers (<see cref="RuleSets.Covering"/>) is checked with its set but not queued: it is held for the late pass
/// (<see cref="Held"/>, <see cref="RuleEngine"/>), which leaves it to the rule when the rule makes the same entry and queues it otherwise. The
/// rules' own change sets are not run here.
/// </summary>
public sealed class PatchEngine(ModDataContext context, PatchSettings settings, Action<string> log, bool holdRuleEdits = false)
{
    #region Run

    /// <summary>
    /// The merged data as this pass sees it.
    /// </summary>
    readonly CurrentData _current = new(context.Data);

    /// <summary>
    /// Queues the applied edits.
    /// </summary>
    readonly EditWriter _writer = new(context);

    /// <summary>
    /// The results.
    /// </summary>
    readonly Summary _summary = new();

    /// <summary>
    /// The troubleshooting helper's plan for this start.
    /// </summary>
    TroubleshootPlan _plan = new(settings, new HashSet<string>(), 0);

    /// <summary>
    /// Runs every change set of <paramref name="files"/> and logs the summary.
    /// </summary>
    public Summary Run(DataFiles files)
    {
        _plan = TroubleshootPlan.For(settings, files, log);
        _summary.Step = _plan.Step;
        var decisions = new Decisions(files.Conflicts);
        foreach (var conflict in files.Conflicts.Conflicts.Where(c => !Decisions.Readable(c)))
            log($"conflict {conflict.Key}: decision '{conflict.Decision}' is not empty, skip, vanilla or one of its sources: treated as undecided.");

        foreach (var file in files.Sources.Where(f => f.Source != RuleSets.Source))
        {
            foreach (var set in file.ChangeSets) Run(set, decisions, _summary);
        }

        foreach (string line in _summary.Lines()) log(line);
        return _summary;
    }

    /// <summary>
    /// The plan of the troubleshooting helper this pass followed (for the rules' late pass).
    /// </summary>
    public TroubleshootPlan Plan => _plan;

    /// <summary>
    /// The edits held for the race rules' late pass, in data order (none without <paramref name="holdRuleEdits"/>).
    /// </summary>
    public List<HeldEdit> Held { get; } = [];

    /// <summary>
    /// Runs one change set and records its outcome; its edits a race rule covers are held, marked applied when the set applies.
    /// </summary>
    void Run(ChangeSet set, Decisions decisions, Summary summary)
    {
        int first = Held.Count;
        if (holdRuleEdits)
        {
            foreach (var edit in set.Edits)
            {
                if (RuleSets.Covering(edit) is { } rule) Held.Add(new HeldEdit(set, edit, rule));
            }
        }

        var outcome = Run(set, decisions);
        summary.Add(set, outcome);
        if (outcome != Outcome.Applied) return;

        var left = summary.LeftOutByDecision.ToHashSet(StringComparer.Ordinal);
        for (int i = first; i < Held.Count; i++)
        {
            if (!left.Contains(Held[i].Edit.Id)) Held[i].Applies = true;
        }
    }

    /// <summary>
    /// One change set's outcome, its edits queued when applied.
    /// </summary>
    Outcome Run(ChangeSet set, Decisions decisions)
    {
        if (Off(set)) return _plan.Original.Includes(set) ? Outcome.OffByHelper : Outcome.Off;
        if (Provider(set) is { } provider)
        {
            log($"left out {set.Id}: provided by {provider} in your load order.");
            return Outcome.Provided;
        }

        if (Unmet(set) is { } need)
        {
            log($"skipped {set.Id}: it needs {need}, which did not apply"
                + $" ({(_summary.Outcomes.TryGetValue(need, out var other) ? Summary.Name(other) : "not run")}).");
            return Outcome.NeedsSet;
        }

        var edits = Decide(set, decisions, out var outcome);
        if (outcome is { } decided) return decided;

        var problem = Check(edits, out bool anyToApply);
        if (problem is { } skip)
        {
            log($"skipped {set.Id}: {skip.Reason}");
            return skip.Outcome;
        }

        if (!anyToApply) return Outcome.AlreadyPresent;

        foreach (var edit in edits) Apply(edit);
        return Outcome.Applied;
    }

    #endregion

    #region Steps

    /// <summary>
    /// Whether the set's source, kind or heading is switched off (one without a toggle counts as on), or the troubleshooting step turns it off.
    /// </summary>
    bool Off(ChangeSet set) => !settings.Includes(set) || _plan.SetsOff.Contains(set.Id);

    /// <summary>
    /// The first standalone mod of <see cref="ChangeSet.ProvidedBy"/> that the load order holds (by file name, case ignored), or null.
    /// </summary>
    string? Provider(ChangeSet set) =>
        set.ProvidedBy?.FirstOrDefault(m => context.Data.Files.Contains(m, StringComparer.OrdinalIgnoreCase));

    /// <summary>
    /// The first set <paramref name="set"/> requires that did not leave its records in the data (applied, already present, or its added records
    /// already there), or null.
    /// </summary>
    string? Unmet(ChangeSet set) => set.Requires?.FirstOrDefault(id =>
        !_summary.Outcomes.TryGetValue(id, out var outcome) || outcome is not (Outcome.Applied or Outcome.AlreadyPresent or Outcome.Exists));

    /// <summary>
    /// The set's edits the decisions keep; <paramref name="outcome"/> is set when the set is skipped (an undecided conflict, logged) or every edit
    /// is left out.
    /// </summary>
    List<Edit> Decide(ChangeSet set, Decisions decisions, out Outcome? outcome)
    {
        outcome = null;
        var kept = new List<Edit>();
        foreach (var edit in set.Edits)
        {
            var (verdict, conflict) = decisions.For(set.Source, edit);
            if (verdict == Decisions.Verdict.SkipSet)
            {
                string why = conflict!.Decision.Trim() == "skip" ? "decided 'skip'" : "has no decision";
                log($"skipped {set.Id}: conflict {conflict.Key} ({conflict.RecordName}, {conflict.Field}) {why}.");
                outcome = Outcome.Undecided;
                return [];
            }

            if (verdict == Decisions.Verdict.Keep) kept.Add(edit);
            else _summary.LeftOutByDecision.Add(edit.Id);
        }

        if (kept.Count == 0) outcome = Outcome.DecidedAway;
        return kept;
    }

    /// <summary>
    /// The first reason the edits cannot all be applied, or null; <paramref name="anyToApply"/> is whether one still holds the base game's value.
    /// </summary>
    (Outcome Outcome, string Reason)? Check(List<Edit> edits, out bool anyToApply)
    {
        anyToApply = false;
        foreach (var edit in edits)
        {
            if (edit.Op is not (EditOps.AddRecord or EditOps.RemoveRecord) && !_current.Exists(edit.Record))
                return (Outcome.Changed, $"record {edit.Record} ({edit.RecordName}) is not loaded (removed by another mod?).");

            var current = _current.Of(edit);
            if (edit.Op == EditOps.RemoveRecord && current.State == States.Present && _current.ChangedByMod(edit.Record) is { } mod)
                return (Outcome.Changed, $"record {edit.Record} ({edit.RecordName}) holds changes from {mod}, which removing it would undo.");

            if (edit.Op == EditOps.AddRecord && current.State == States.Present)
                return (Outcome.Exists, $"record {edit.Record} ({edit.RecordName}) already exists (is the original mod loaded?).");

            if (edit.Starts().Any(s => RecordValues.Same(current, s.Expected)))
            {
                anyToApply = true;
                continue;
            }

            if (edit.Starts().Any(s => RecordValues.Same(current, s.New))) continue;

            return (Outcome.Changed, Mismatch(edit, current));
        }
        return null;
    }

    /// <summary>
    /// The log text for a value that matches neither the base game's nor the new one.
    /// </summary>
    string Mismatch(Edit edit, ValueState current)
    {
        string what = edit.Op switch
        {
            EditOps.Field => $"field '{edit.Field}'",
            EditOps.Reference => $"'{edit.List}' entry {edit.TargetName ?? edit.Target}",
            EditOps.Instance => $"instance {edit.Instance}",
            EditOps.Rename => "name",
            _ => "the record",
        };
        string also = string.Concat((edit.BuildsOn ?? []).Select(b => $" or {b.Mod}'s {RecordValues.Text(b.Expected)}"));
        return $"{edit.RecordName} ({edit.Record}) {what} is {RecordValues.Text(current)}, expected the base game's "
            + $"{RecordValues.Text(edit.Expected)}{also} (changed by another mod).";
    }

    /// <summary>
    /// Queues one edit whose current value is the base game's, or one it builds on (<see cref="Edit.BuildsOn"/>: that one's new value is
    /// written); one already holding a new value is not queued again.
    /// </summary>
    void Apply(Edit edit)
    {
        var current = _current.Of(edit);
        if (edit.Starts().Any(s => RecordValues.Same(current, s.New))) return;
        if (holdRuleEdits && RuleSets.Covering(edit) is not null) return;

        var start = edit.Starts().First(s => RecordValues.Same(current, s.Expected));
        if (start.Mod is not null) log($"{edit.Id}: built on {start.Mod}'s {RecordValues.Text(start.Expected)}: {RecordValues.Text(start.New)}.");
        _writer.Write(edit, start.New);
        _current.Queued(edit, start.New);
    }

    #endregion
}

/// <summary>
/// An explicit edit a race rule covers, held for the late pass: its set, the rule, and whether its set applied (so the edit is queued there when the
/// rule does not make the same entry).
/// </summary>
public sealed class HeldEdit(ChangeSet set, Edit edit, RaceRule rule)
{
    /// <summary>
    /// The change set it belongs to.
    /// </summary>
    public ChangeSet Set { get; } = set;

    /// <summary>
    /// The edit.
    /// </summary>
    public Edit Edit { get; } = edit;

    /// <summary>
    /// The rule covering it.
    /// </summary>
    public RaceRule Rule { get; } = rule;

    /// <summary>
    /// Whether its set applied and no decision left it out.
    /// </summary>
    public bool Applies { get; set; }
}
