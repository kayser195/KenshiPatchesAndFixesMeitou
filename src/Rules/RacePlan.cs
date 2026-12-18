using Meitou.Data;
using Meitou.Data.Fcs;

namespace KenshiPatchesAndFixesMeitou.Rules;

/// <summary>
/// One race filter entry a rule adds: the record (a DIALOGUE or DIALOGUE_LINE), the list, the race and the entry's three values.
/// </summary>
public sealed record RaceAddition(string Record, string RecordName, string RecordType, string List, string Target, string TargetName, int[] Values)
{
    /// <summary>
    /// The edit key the explicit data uses for the same entry (<c>EditKeys.Reference</c>).
    /// </summary>
    public string Key => $"{Record}|ref|{List}|{Target}";
}

/// <summary>
/// Works out what the race rules add to some game data. Pure and deterministic: the records are visited in ordinal string id order, then each
/// rule's lists and pairs in their order; nothing random, timed or hashed decides anything.
/// </summary>
public sealed class RacePlan
{
    #region Data

    /// <summary>
    /// The data the plan reads.
    /// </summary>
    readonly GameDatabase _data;

    /// <summary>
    /// The DIALOGUE and DIALOGUE_LINE records, in ordinal string id order.
    /// </summary>
    readonly List<GameRecord> _dialogue;

    /// <summary>
    /// The records listing each dialogue record in <c>lines</c>.
    /// </summary>
    readonly Dictionary<string, List<string>> _parents = new(StringComparer.Ordinal);

    /// <summary>
    /// A plan over <paramref name="data"/>.
    /// </summary>
    public RacePlan(GameDatabase data)
    {
        _data = data;
        _dialogue =
        [
            .. data.Records.Values
                .Where(r => r.Type is FcsRecordType.Dialogue or FcsRecordType.DialogueLine)
                .OrderBy(r => r.StringId, StringComparer.Ordinal),
        ];
        foreach (var r in _dialogue)
        {
            foreach (var line in r.GetReferences("lines"))
            {
                if (!_parents.TryGetValue(line.TargetStringId, out var list)) _parents[line.TargetStringId] = list = [];
                list.Add(r.StringId);
            }
        }
    }

    #endregion

    #region Plan

    /// <summary>
    /// What <paramref name="rule"/> adds: each entry a filter lacks (by <paramref name="has"/>, else by the data itself) beside its pair's race, on
    /// every record the rule does not exclude.
    /// </summary>
    public List<RaceAddition> Additions(RaceRule rule, Func<string, string, string, bool>? has = null)
    {
        has ??= Has;
        var additions = new List<RaceAddition>();
        foreach (var record in _dialogue)
        {
            if (Excluded(rule, record.StringId)) continue;

            foreach (string list in rule.Lists)
            {
                foreach (var pair in rule.Pairs)
                {
                    if (record.GetReferences(list).FirstOrDefault(x => x.TargetStringId == pair.From) is not { TargetStringId: not null } from) continue;
                    if (has(record.StringId, list, pair.To)) continue;

                    int[] values = [from.Values.Value0, from.Values.Value1, from.Values.Value2];
                    string name = _data.Find(pair.To)?.Name ?? pair.ToName;
                    additions.Add(new RaceAddition(record.StringId, record.Name, record.Type.ToString(), list, pair.To, name, values));
                }
            }
        }
        return additions;
    }

    /// <summary>
    /// Whether <paramref name="rule"/> leaves <paramref name="record"/> alone: it is listed, or (for a <see cref="ExclusionScope.Tree"/> entry) a
    /// record above it through <c>lines</c>, at any depth, is.
    /// </summary>
    public bool Excluded(RaceRule rule, string record)
    {
        if (rule.Exclusions.Any(e => e.Record == record)) return true;

        var trees = rule.Exclusions.Where(e => e.Scope == ExclusionScope.Tree).Select(e => e.Record).ToHashSet(StringComparer.Ordinal);
        return Ancestors(record).Any(trees.Contains);
    }

    /// <summary>
    /// Every record above <paramref name="record"/> through <c>lines</c> (not itself), each once.
    /// </summary>
    public HashSet<string> Ancestors(string record)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var stack = new Stack<string>(_parents.GetValueOrDefault(record) ?? []);
        while (stack.Count > 0)
        {
            string id = stack.Pop();
            if (!seen.Add(id)) continue;

            foreach (string parent in _parents.GetValueOrDefault(id) ?? []) stack.Push(parent);
        }
        return seen;
    }

    /// <summary>
    /// Whether the data's <paramref name="record"/> names <paramref name="race"/> in <paramref name="list"/>.
    /// </summary>
    bool Has(string record, string list, string race) =>
        _data.Find(record) is { } r && r.GetReferences(list).Any(x => x.TargetStringId == race);

    #endregion
}
