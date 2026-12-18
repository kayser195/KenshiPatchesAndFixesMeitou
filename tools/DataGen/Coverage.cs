using KenshiPatchesAndFixesMeitou.Model;
using Meitou.Data;

namespace DataGen;

/// <summary>
/// What the mod's data carries of another mod: each change that mod makes to the base game (<see cref="Statement"/>) is found in the data with
/// the same value (by record id, or through a record the data adds with the same content under another id), set otherwise, or not at all. Used by
/// DataLint's integration report and by DataGen to mark change sets a standalone mod already provides (<see cref="ChangeSet.ProvidedBy"/>).
/// </summary>
sealed class Coverage
{
    #region Data

    /// <summary>
    /// The data's edits by key (<see cref="EditKeys.Of"/>), each with its set; edits a default conflict decision leaves out are not listed.
    /// </summary>
    public Dictionary<string, List<(ChangeSet Set, Edit Edit)>> ByKey { get; } = new(StringComparer.Ordinal);

    /// <summary>
    /// The records the data adds, by id.
    /// </summary>
    public Dictionary<string, (ChangeSet Set, Edit Edit)> Added { get; } = new(StringComparer.Ordinal);

    /// <summary>
    /// The base game.
    /// </summary>
    readonly GameDatabase _db;

    /// <summary>
    /// Indexes the change sets of <paramref name="files"/> (each source's own sets), leaving out the edits <paramref name="conflicts"/>' decisions
    /// leave out.
    /// </summary>
    public Coverage(IEnumerable<DataFile> files, ConflictFile? conflicts, GameDatabase db)
    {
        _db = db;
        var decided = (conflicts?.Conflicts ?? []).Where(c => c.Decision.Trim().Length > 0)
            .ToDictionary(c => c.Key, c => c.Decision.Trim(), StringComparer.Ordinal);
        foreach (var file in files)
        {
            foreach (var set in file.ChangeSets)
            {
                foreach (var edit in set.Edits)
                {
                    string key = EditKeys.Of(edit);
                    if (decided.TryGetValue(key, out string? decision) && decision != set.Source) continue;

                    if (!ByKey.TryGetValue(key, out var list)) ByKey[key] = list = [];
                    list.Add((set, edit));
                    if (edit.Op == EditOps.AddRecord) Added.TryAdd(edit.Record, (set, edit));
                }
            }
        }
    }

    #endregion

    #region One mod

    /// <summary>
    /// How the data covers the changing statements of one mod.
    /// </summary>
    public ModCoverage Of(string mod, IReadOnlyList<Statement> statements)
    {
        var changes = statements.Where(s => s.Changes).ToList();
        var map = MapAdded(changes);
        var result = new ModCoverage(mod, map);
        foreach (var s in changes)
        {
            var edit = s.Edit;
            if (edit.Op == EditOps.AddRecord)
            {
                if (Added.ContainsKey(edit.Record)) result.Carried.Add((s, Added[edit.Record].Set));
                else if (map.TryGetValue(edit.Record, out string? mine))
                {
                    if (Added.TryGetValue(mine, out var add)) result.Equivalent.Add((s, add.Set, mine));
                    else result.InBase.Add((s, mine));
                }
                else result.Missing.Add(s);
                continue;
            }

            string record = map.GetValueOrDefault(edit.Record, edit.Record);
            string? target = edit.Target is null ? null : map.GetValueOrDefault(edit.Target, edit.Target);
            var key = Key(edit, record, target);
            if (ByKey.TryGetValue(key, out var found))
            {
                var same = found.FirstOrDefault(f => RecordValues.Same(f.Edit.New, edit.New));
                if (same.Set is not null)
                {
                    if (record == edit.Record && target == edit.Target) result.Carried.Add((s, same.Set));
                    else result.Equivalent.Add((s, same.Set, target ?? record));
                }
                else result.Differs.Add((s, found[0].Set, RecordValues.Text(found[0].Edit.New)));
                continue;
            }

            // A reference to a record the mod adds, mapped to a base record with the same content: the base already holds that entry if the
            // base record does.
            if (edit.Op == EditOps.Reference && target != edit.Target && _db.Find(record) is { } known
                && RecordValues.Same(RecordValues.Reference(known, edit.List!, target!), edit.New))
            {
                result.InBase.Add((s, target!));
                continue;
            }
            result.Missing.Add(s);
        }
        return result;
    }

    /// <summary>
    /// The key of <paramref name="edit"/> with its record and target replaced.
    /// </summary>
    static string Key(Edit edit, string record, string? target) => edit.Op switch
    {
        EditOps.Field => EditKeys.Field(record, edit.FieldType!, edit.Field!),
        EditOps.Reference => EditKeys.Reference(record, edit.List!, target!),
        EditOps.Instance => $"{record}|inst|{edit.Instance}",
        EditOps.Rename => $"{record}|name",
        _ => EditKeys.Record(record),
    };

    #endregion

    #region Same content under another id

    /// <summary>
    /// Maps each record the mod adds that the data does not add under the same id to a record of the same type and the same fields (names aside)
    /// that the data adds or the base game holds, whose reference entries include every entry of the mod's record (targets compared through the
    /// map). A record with more than one such match is mapped only when the references single one out.
    /// </summary>
    Dictionary<string, string> MapAdded(List<Statement> changes)
    {
        var adds = changes.Where(s => s.Edit.Op == EditOps.AddRecord && !Added.ContainsKey(s.Edit.Record)).Select(s => s.Edit).ToList();
        var candidates = new Dictionary<string, List<Candidate>>(StringComparer.Ordinal);
        var index = Index();
        foreach (var add in adds)
        {
            if (index.TryGetValue((add.RecordType, Fields(add.Content)), out var list)) candidates[add.Record] = list;
        }

        var map = new Dictionary<string, string>(StringComparer.Ordinal);
        for (int pass = 0; pass < 4; pass++)
        {
            foreach (var add in adds)
            {
                if (!candidates.TryGetValue(add.Record, out var list)) continue;

                var refs = Refs(add.Content);
                var fits = list.Where(c => refs.All(r => c.Refs.Contains((r.List, Map(r.Target), r.Values)))).ToList();
                if (fits.Count == 1) map[add.Record] = fits[0].Id;
                else map.Remove(add.Record);
            }
        }
        return map;

        string Map(string target) => map.GetValueOrDefault(target, target);
    }

    /// <summary>
    /// The records the data adds and the base game's, by type and fields (built once).
    /// </summary>
    Dictionary<(string Type, string Fields), List<Candidate>> Index()
    {
        if (_index is not null) return _index;

        _index = [];
        foreach (var a in Added.Values) Add((a.Edit.RecordType, Fields(a.Edit.Content)), new Candidate(a.Edit.Record, Refs(a.Edit.Content)));
        foreach (var r in _db.Records.Values)
        {
            Add((r.Type.ToString(), BaseFields(r)), new Candidate(r.StringId, [.. r.ReferenceLists.SelectMany(l => r.GetReferences(l).Select(x =>
                (l, x.TargetStringId, $"{x.Values.Value0} {x.Values.Value1} {x.Values.Value2}")))]));
        }
        return _index;

        void Add((string, string) key, Candidate c)
        {
            if (!_index.TryGetValue(key, out var list)) _index[key] = list = [];
            list.Add(c);
        }
    }

    Dictionary<(string Type, string Fields), List<Candidate>>? _index;

    /// <summary>
    /// A record a mod's added record may match.
    /// </summary>
    sealed record Candidate(string Id, HashSet<(string List, string Target, string Values)> Refs);

    /// <summary>
    /// An added record's fields as one comparable text.
    /// </summary>
    static string Fields(RecordContent? content) => string.Join("\n", (content?.Fields ?? [])
        .Select(f => $"{f.FieldType}:{f.Field}={f.Value.GetRawText()}").Order(StringComparer.Ordinal));

    /// <summary>
    /// A base record's fields in the form of <see cref="Fields(RecordContent?)"/>.
    /// </summary>
    static string BaseFields(GameRecord r)
    {
        var lines = new List<string>();
        foreach (var (k, v) in r.Bools) lines.Add($"{FieldTypes.Bool}:{k}={RecordValues.Json(v).GetRawText()}");
        foreach (var (k, v) in r.Ints) lines.Add($"{FieldTypes.Int}:{k}={RecordValues.Json(v).GetRawText()}");
        foreach (var (k, v) in r.Floats) lines.Add($"{FieldTypes.Float}:{k}={RecordValues.Json(v).GetRawText()}");
        foreach (var (k, v) in r.Vector3S) lines.Add($"{FieldTypes.Vec3}:{k}={RecordValues.Json(new[] { v.X, v.Y, v.Z }).GetRawText()}");
        foreach (var (k, v) in r.Vector4S) lines.Add($"{FieldTypes.Vec4}:{k}={RecordValues.Json(new[] { v.X, v.Y, v.Z, v.W }).GetRawText()}");
        foreach (var (k, v) in r.Strings) lines.Add($"{FieldTypes.String}:{k}={RecordValues.Json(v).GetRawText()}");
        foreach (var (k, v) in r.Filenames) lines.Add($"{FieldTypes.Filename}:{k}={RecordValues.Json(v).GetRawText()}");
        return string.Join("\n", lines.Order(StringComparer.Ordinal));
    }

    /// <summary>
    /// An added record's reference entries.
    /// </summary>
    static HashSet<(string List, string Target, string Values)> Refs(RecordContent? content) =>
        [.. (content?.References ?? []).Select(r => (r.List, r.Target, string.Join(' ', r.Values)))];

    #endregion

    #region Provided by a standalone mod

    /// <summary>
    /// The edit keys (in the data's terms) of the changes <paramref name="coverage"/>'s mod makes itself: the same change on the same record, or the
    /// same change naming its own record with the same content where the data names its own (an added record counts when the mod adds one with
    /// the same content). <paramref name="copied"/> holds those that would apply twice if both made them: the ones made under another id, and the
    /// added records (an added record the mod adds too under the same id makes the data's set skip).
    /// </summary>
    public static HashSet<string> Made(ModCoverage coverage, out HashSet<string> copied)
    {
        var made = new HashSet<string>(StringComparer.Ordinal);
        copied = new HashSet<string>(StringComparer.Ordinal);
        foreach (var (s, _) in coverage.Carried)
        {
            made.Add(s.Key);
            if (s.Edit.Op == EditOps.AddRecord) copied.Add(s.Key);
        }
        foreach (var (s, _, _) in coverage.Equivalent)
        {
            string record = coverage.Map.GetValueOrDefault(s.Edit.Record, s.Edit.Record);
            string? target = s.Edit.Target is null ? null : coverage.Map.GetValueOrDefault(s.Edit.Target, s.Edit.Target);
            string key = s.Edit.Op == EditOps.AddRecord ? EditKeys.Record(record) : Key(s.Edit, record, target);
            made.Add(key);
            copied.Add(key);
        }
        return made;
    }

    /// <summary>
    /// Whether <paramref name="coverage"/>'s mod makes every edit of <paramref name="set"/> itself (<see cref="Made"/>).
    /// </summary>
    public static bool Provides(ModCoverage coverage, ChangeSet set)
    {
        var made = Made(coverage, out _);
        return set.Edits.Count > 0 && set.Edits.All(e => made.Contains(EditKeys.Of(e)));
    }

    #endregion
}

/// <summary>
/// One mod's changes as the data covers them: carried under the same ids, carried through records the data adds with the same content
/// (<see cref="Equivalent"/>, with the data's id), already in the base game through such a record, set to another value, or missing.
/// </summary>
sealed class ModCoverage(string mod, Dictionary<string, string> map)
{
    public string Mod { get; } = mod;

    /// <summary>
    /// The mod's added records mapped to the data's (or the base game's) records of the same content.
    /// </summary>
    public Dictionary<string, string> Map { get; } = map;

    public List<(Statement Statement, ChangeSet Set)> Carried { get; } = [];

    public List<(Statement Statement, ChangeSet Set, string Mine)> Equivalent { get; } = [];

    public List<(Statement Statement, string BaseRecord)> InBase { get; } = [];

    public List<(Statement Statement, ChangeSet Set, string Ours)> Differs { get; } = [];

    public List<Statement> Missing { get; } = [];

    /// <summary>
    /// Changes in all.
    /// </summary>
    public int Total => Carried.Count + Equivalent.Count + InBase.Count + Differs.Count + Missing.Count;

    /// <summary>
    /// Changes the data makes too (carried, equivalent or already in the base game).
    /// </summary>
    public int Covered => Carried.Count + Equivalent.Count + InBase.Count;
}
