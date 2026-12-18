using KenshiPatchesAndFixesMeitou.Model;

namespace KenshiPatchesAndFixesMeitou.Rules;

/// <summary>
/// The race rules as a data file of their own (source <c>rules</c>), one change set per rule, so they have toggles, preset values and units in the
/// troubleshooting helper like every heading of the source mods. A rule's edits here are only what it covers, for the helper's weights and texts:
/// every explicit edit of the data files that adds one of its races to one of its lists (once per entry). What a rule really adds is worked out on
/// the game data in the late pass (<see cref="RacePlan"/>), so it also reaches dialogue other mods add.
/// </summary>
public static class RuleSets
{
    /// <summary>
    /// The rules' source key: their source toggle and the prefix of their change set ids.
    /// </summary>
    public const string Source = "rules";

    /// <summary>
    /// The name the Mods page and the helper show.
    /// </summary>
    public const string SourceName = "Race rules";

    /// <summary>
    /// The rules' data file, from the explicit edits of <paramref name="sources"/>.
    /// </summary>
    public static DataFile File(IEnumerable<DataFile> sources)
    {
        var edits = sources.Where(f => f.Source != Source).SelectMany(f => f.ChangeSets).SelectMany(s => s.Edits).ToList();
        var file = new DataFile { Source = Source, SourceName = SourceName, GeneratedFrom = "src/Rules/RaceRules.cs" };
        foreach (var rule in RaceRules.All)
        {
            var covered = edits
                .Where(e => Covering(e) == rule)
                .DistinctBy(EditKeys.Of)
                .OrderBy(EditKeys.Of, StringComparer.Ordinal)
                .Select(Copy);
            file.ChangeSets.Add(new ChangeSet
            {
                Id = rule.SetId,
                Source = Source,
                Kind = Kinds.Fix,
                Category = rule.Heading,
                Description = rule.Description,
                Edits = [.. covered],
            });
        }
        return file;
    }

    /// <summary>
    /// The rule whose entries <paramref name="edit"/> adds (an entry of one of its races in one of its lists), or null.
    /// </summary>
    public static RaceRule? Covering(Edit edit) => Adds(edit)
        ? RaceRules.All.FirstOrDefault(r => r.Lists.Contains(edit.List) && r.Pairs.Any(p => p.To == edit.Target))
        : null;

    /// <summary>
    /// The rule of change set <paramref name="setId"/>, or null.
    /// </summary>
    public static RaceRule? Rule(string setId) => RaceRules.All.FirstOrDefault(r => r.SetId == setId);

    /// <summary>
    /// Whether <paramref name="edit"/> adds a reference list entry that is not there.
    /// </summary>
    public static bool Adds(Edit edit) =>
        edit.Op == EditOps.Reference && edit.Expected.State == States.Absent && edit.New.State == States.Value;

    /// <summary>
    /// A rule's copy of an explicit edit, with an id of the rules.
    /// </summary>
    static Edit Copy(Edit e) => new()
    {
        Id = $"{Source}:{EditKeys.Of(e)}",
        Op = e.Op,
        Record = e.Record,
        RecordName = e.RecordName,
        RecordType = e.RecordType,
        List = e.List,
        Target = e.Target,
        TargetName = e.TargetName,
        Expected = e.Expected,
        New = e.New,
    };

    /// <summary>
    /// The edit that adds <paramref name="addition"/>, as the late pass writes it.
    /// </summary>
    public static Edit Edit(RaceRule rule, RaceAddition addition) => new()
    {
        Id = $"{rule.SetId}:{addition.Key}",
        Op = EditOps.Reference,
        Record = addition.Record,
        RecordName = addition.RecordName,
        RecordType = addition.RecordType,
        List = addition.List,
        Target = addition.Target,
        TargetName = addition.TargetName,
        Expected = new ValueState { State = States.Absent },
        New = new ValueState { State = States.Value, Values = addition.Values },
    };
}
