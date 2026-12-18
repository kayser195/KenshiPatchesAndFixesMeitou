using KenshiPatchesAndFixesMeitou.Model;

namespace KenshiPatchesAndFixesMeitou.Engine;

/// <summary>
/// What the conflict file's decisions say about one edit: keep it, leave it out (another source's version, or the base game's, was chosen), or
/// skip its whole change set (undecided).
/// </summary>
public sealed class Decisions
{
    /// <summary>
    /// What to do with one edit.
    /// </summary>
    public enum Verdict
    {
        /// <summary>
        /// No conflict, or this source's version was chosen.
        /// </summary>
        Keep,

        /// <summary>
        /// Another source's version or the base game's was chosen: the edit is left out, the rest of its change set applies.
        /// </summary>
        LeaveOut,

        /// <summary>
        /// The conflict is undecided (or decided <c>skip</c>): the edit's change set is skipped.
        /// </summary>
        SkipSet,
    }

    /// <summary>
    /// The conflicts by key.
    /// </summary>
    readonly Dictionary<string, Conflict> _byKey;

    /// <summary>
    /// Indexes <paramref name="file"/>'s conflicts.
    /// </summary>
    public Decisions(ConflictFile file)
    {
        _byKey = new(StringComparer.Ordinal);
        foreach (var c in file.Conflicts) _byKey.TryAdd(c.Key, c);
    }

    /// <summary>
    /// The verdict on <paramref name="edit"/> of <paramref name="source"/>, and the conflict that decided it (null when there is none). An edit
    /// matches a conflict on its own key or on its record's (a record one source removes while another changes it).
    /// </summary>
    public (Verdict Verdict, Conflict? Conflict) For(string source, Edit edit)
    {
        var conflict = _byKey.GetValueOrDefault(EditKeys.Of(edit)) ?? _byKey.GetValueOrDefault(EditKeys.Record(edit.Record));
        if (conflict is null || conflict.Versions.All(v => v.Source != source)) return (Verdict.Keep, null);

        string decision = conflict.Decision.Trim();
        if (decision.Length == 0 || decision == "skip") return (Verdict.SkipSet, conflict);
        if (decision == source) return (Verdict.Keep, conflict);
        if (decision == "vanilla" || conflict.Versions.Any(v => v.Source == decision)) return (Verdict.LeaveOut, conflict);

        return (Verdict.SkipSet, conflict);
    }

    /// <summary>
    /// Whether <paramref name="conflict"/>'s decision is one this engine reads (empty, <c>skip</c>, <c>vanilla</c> or one of its sources).
    /// </summary>
    public static bool Readable(Conflict conflict)
    {
        string decision = conflict.Decision.Trim();
        return decision is "" or "skip" or "vanilla" || conflict.Versions.Any(v => v.Source == decision);
    }
}
