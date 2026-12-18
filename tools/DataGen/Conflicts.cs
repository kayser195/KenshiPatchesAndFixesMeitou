using KenshiPatchesAndFixesMeitou.Model;

namespace DataGen;

/// <summary>
/// Compares what the sources say about the same record, field, reference entry or instance: a conflict where they say different things and at
/// least one changes the base game (one listing the base game's value again counts, as in a load order it puts the value back), or where one
/// removes a record another changes; identical changes where two or more change it the same way.
/// </summary>
static class Conflicts
{
    #region Finding

    /// <summary>
    /// The conflict file for <paramref name="statements"/> (per source, in load order), with the decisions of <paramref name="previous"/> kept.
    /// </summary>
    public static ConflictFile Find(IReadOnlyList<(string Source, List<Statement> Statements)> statements, ConflictFile? previous)
    {
        var file = new ConflictFile { DecisionHelp = DecisionHelp };
        var byKey = statements
            .SelectMany(s => s.Statements)
            .GroupBy(s => s.Key)
            .Where(g => g.Count() > 1 && g.Any(s => s.Changes))
            .OrderBy(g => g.Key, StringComparer.Ordinal);
        foreach (var group in byKey)
        {
            var list = group.ToList();
            if (list.Select(s => RecordValues.Text(s.Edit.New)).Distinct().Count() > 1) file.Conflicts.Add(Conflict(list));
            else if (list.Count(s => s.Changes) > 1) file.Identical.Add(Identical(list));
        }

        file.Conflicts.AddRange(RemovedButChanged(statements));
        foreach (var conflict in file.Conflicts) conflict.InTheGame = ConflictNotes.For(conflict);
        file.EditedByAll.AddRange(EditedByAll(statements, file.Conflicts));
        Keep(file, previous);
        return file;
    }

    /// <summary>
    /// How to write a decision, for the file's readers.
    /// </summary>
    const string DecisionHelp = "Empty: undecided, every change set holding a conflicting edit is skipped and logged. A source key (upk, shidan, "
        + "crunk): that source's edit is applied, the others' are left out and the rest of their change sets still apply. vanilla: every "
        + "source's edit is left out. skip: like undecided, without the 'undecided' log line. Rerunning tools/DataGen keeps decisions by key.";

    /// <summary>
    /// Records one source removes while another changes them.
    /// </summary>
    static IEnumerable<Conflict> RemovedButChanged(IReadOnlyList<(string Source, List<Statement> Statements)> statements)
    {
        var removals = statements.SelectMany(s => s.Statements).Where(s => s.Edit.Op == EditOps.RemoveRecord);
        foreach (var removal in removals)
        {
            var others = statements
                .Where(s => s.Source != removal.Source)
                .Select(s => s.Statements.FirstOrDefault(x => x.Edit.Record == removal.Edit.Record && x.Changes && x.Edit.Op != EditOps.RemoveRecord))
                .OfType<Statement>()
                .ToList();
            if (others.Count == 0) continue;

            var conflict = Base(removal.Edit, EditKeys.Record(removal.Edit.Record), "the record itself", "present");
            conflict.Versions.Add(new() { Source = removal.Source, Value = "removed", Changes = true, Effect = "Deletes the record." });
            foreach (var other in others)
            {
                int count = statements.First(s => s.Source == other.Source).Statements.Count(x => x.Edit.Record == other.Edit.Record && x.Changes);
                conflict.Versions.Add(new()
                {
                    Source = other.Source, Value = $"kept, {count} change(s)", Changes = true,
                    Effect = $"Keeps the record and changes it ({count} change(s), e.g. {Effects.Of(other)})",
                });
            }
            yield return conflict;
        }
    }

    /// <summary>
    /// The records every source changes, with how many conflicts each holds.
    /// </summary>
    static IEnumerable<SharedRecord> EditedByAll(IReadOnlyList<(string Source, List<Statement> Statements)> statements, List<Conflict> conflicts)
    {
        var perSource = statements.Select(s => s.Statements.Where(x => x.Changes).Select(x => x.Edit.Record).ToHashSet()).ToList();
        var shared = perSource.Skip(1).Aggregate(new HashSet<string>(perSource[0]), (all, next) => [.. all.Intersect(next)]);
        var first = statements[0].Statements.Where(s => shared.Contains(s.Edit.Record)).GroupBy(s => s.Edit.Record).Select(g => g.First().Edit);
        return first
            .Select(e => new SharedRecord(e.Record, e.RecordName, e.RecordType, conflicts.Count(c => c.Record == e.Record)))
            .OrderBy(r => r.RecordType, StringComparer.Ordinal)
            .ThenBy(r => r.RecordName, StringComparer.Ordinal);
    }

    /// <summary>
    /// Keeps the decisions of the previous file, by key.
    /// </summary>
    static void Keep(ConflictFile file, ConflictFile? previous)
    {
        if (previous is null) return;

        var decided = previous.Conflicts.Where(c => c.Decision.Length > 0).ToDictionary(c => c.Key, c => c.Decision);
        foreach (var conflict in file.Conflicts) conflict.Decision = decided.GetValueOrDefault(conflict.Key, "");
    }

    #endregion

    #region Entries

    /// <summary>
    /// A conflict over one key.
    /// </summary>
    static Conflict Conflict(List<Statement> list)
    {
        var edit = list[0].Edit;
        var conflict = Base(edit, list[0].Key, Effects.FieldText(edit), RecordValues.Text(edit.Expected));
        foreach (var s in list)
            conflict.Versions.Add(new() { Source = s.Source, Value = RecordValues.Text(s.Edit.New), Changes = s.Changes, Effect = Effects.Of(s) });
        return conflict;
    }

    /// <summary>
    /// A conflict's record, field, meaning and base value, without versions.
    /// </summary>
    static Conflict Base(Edit edit, string key, string field, string vanilla) => new()
    {
        Key = key,
        Record = edit.Record,
        RecordName = edit.RecordName,
        RecordType = edit.RecordType,
        Field = field,
        Meaning = Effects.Meaning(edit),
        Vanilla = vanilla,
    };

    /// <summary>
    /// An identical change.
    /// </summary>
    static IdenticalEdit Identical(List<Statement> list)
    {
        var edit = list[0].Edit;
        string[] sources = [.. list.Where(s => s.Changes).Select(s => s.Source)];
        return new(list[0].Key, edit.RecordName, edit.RecordType, Effects.FieldText(edit), RecordValues.Text(edit.Expected), RecordValues.Text(edit.New), sources);
    }

    #endregion
}
