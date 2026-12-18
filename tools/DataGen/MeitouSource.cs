using KenshiPatchesAndFixesMeitou.Model;
using Meitou.Data;

namespace DataGen;

/// <summary>
/// This mod's own change sets (<c>data/meitou.json</c>, source "meitou"), which load after the three sources' and are checked the same way: each
/// edit applies only while its record still holds the base game's value. They finish what the sources left unfinished:
/// <list type="bullet">
/// <item>the record changes of a mod one source took in that its file lacks (<see cref="Complete"/>: Guards Give a Shit's rescue addon on
/// 'Guard town shifts -base', and that mod's unused 'higher priority' package), so this mod carries all of that mod;</item>
/// <item>text fixes the Unofficial Patches makes only in sets left out for their files (<see cref="FromLeftOut"/>), without the file parts;</item>
/// <item>one typo no source fixes (<see cref="Typos"/>).</item>
/// </list>
/// </summary>
static class MeitouSource
{
    public const string Key = "meitou";

    public const string Name = "Kenshi Patches and Fixes Meitou";

    public const string Ai = "AI";

    public const string Text = "Text";

    public const string Portraits = "Portraits (characters)";

    /// <summary>
    /// The sets of a standalone mod taken in whole: every changing statement of <paramref name="statements"/> (the mod's .mod diffed against the
    /// base game), one set per record as the sources' sets are grouped, under <paramref name="category"/>, for this mod's own source.
    /// </summary>
    public static List<ChangeSet> WholeMod(string mod, IReadOnlyList<Statement> statements, string category, string kind,
        Func<string, bool> allowed, Func<string, List<Edit>, string> description, string label) =>
        WholeMod(Key, mod, statements, category, kind, allowed, description, label);

    /// <summary>
    /// The sets of a standalone mod taken in whole, for source <paramref name="source"/> (this mod's own, or a source of its own for the mod):
    /// every changing statement of <paramref name="statements"/>, one set per record (<c>&lt;source&gt;/&lt;category&gt;/&lt;record&gt;/&lt;label&gt;</c>),
    /// under <paramref name="category"/>. Only field edits and reference value edits are taken, and only those <paramref name="allowed"/> names:
    /// <c>&lt;record type&gt;|&lt;field&gt;</c> for a field, <c>&lt;record type&gt;|ref:&lt;list&gt;</c> for a reference entry whose values change
    /// (the entry there before and after). The removal of an instance the base game does not have changes nothing and is dropped (counted in
    /// <paramref name="dropped"/>). Anything else (a new version of the mod) stops generation for review.
    /// </summary>
    public static List<ChangeSet> WholeMod(string source, string mod, IReadOnlyList<Statement> statements, string category, string kind,
        Func<string, bool> allowed, Func<string, List<Edit>, string> description, string label) =>
        WholeMod(source, mod, statements, category, kind, allowed, description, label, out _);

    /// <inheritdoc cref="WholeMod(string, string, IReadOnlyList{Statement}, string, string, Func{string, bool}, Func{string, List{Edit}, string}, string)"/>
    public static List<ChangeSet> WholeMod(string source, string mod, IReadOnlyList<Statement> statements, string category, string kind,
        Func<string, bool> allowed, Func<string, List<Edit>, string> description, string label, out int dropped)
    {
        var all = statements.Where(x => x.Changes).Select(x => x.Edit).ToList();
        var noOps = all.Where(e => e.Op == EditOps.Instance && e.Expected.State == States.Absent && e.New.State == States.Removed).ToList();
        dropped = noOps.Count;
        var changes = all.Except(noOps).ToList();
        var odd = changes.FirstOrDefault(e => Allowed(e) is not { } key || !allowed(key));
        if (odd is not null)
            throw new InvalidOperationException($"{mod}: unexpected edit {odd.Op} {odd.RecordType} '{odd.RecordName}' {odd.Field ?? odd.List}: review before taking it in");

        return
        [
            .. changes.GroupBy(e => e.Record, StringComparer.Ordinal).OrderBy(g => g.Key, StringComparer.Ordinal).Select(g => new ChangeSet
            {
                Id = $"{source}/{ChangeSets.Slug(category)}/{g.Key}/{label}",
                Source = source,
                Kind = kind,
                Category = category,
                Description = description(g.First().RecordName.Trim(), [.. g]),
                Edits = [.. g.Select(Copy)],
            }),
        ];

        static string? Allowed(Edit e) => e.Op switch
        {
            EditOps.Field => $"{e.RecordType}|{e.Field}",
            EditOps.Reference when e.Expected.State == States.Value && e.New.State == States.Value => $"{e.RecordType}|ref:{e.List}",
            _ => null,
        };
    }

    /// <summary>
    /// The text edits taken from left-out UPK sets: record, the edit's op and field (null for a rename), and the set's description.
    /// </summary>
    static readonly (string Record, string Op, string? Field, string Description)[] LeftOutText =
    [
        ("96186-Newwworld.mod", EditOps.Field, "description",
            "KLR Series Arm (left): \"it's\" becomes \"its\" in the description. The Unofficial Patches makes this fix (Unofficial Kenshi Patch, by "
            + "Lyston) in a set that also changes the arm's icon to a file only its own folder holds, so that "
            + "set is left out; this is the text part alone."),
        ("96187-Newwworld.mod", EditOps.Field, "description",
            "KLR Series Arm (right): \"it's\" becomes \"its\" in the description. The Unofficial Patches makes this fix (Unofficial Kenshi Patch, by "
            + "Lyston) in a set that also changes the arm's icon to a file only its own folder holds, so that set is left out; this is the text "
            + "part alone."),
        ("96409-Dialogue.mod", EditOps.Rename, null,
            "Gurgler Head is renamed \"King Gurgler Head\": it is the head of a King Gurgler, as its description says. The Unofficial Patches makes "
            + "this rename (Fishsticks - Gurgler Limb Mod, by CamelSpyd3r) in a set that also points the item at a mesh only its own folder holds, "
            + "so that set is left out; this is the rename alone."),
    ];

    /// <summary>
    /// Typos no source fixes: record, field, the wrong text and the right one, and the set's description.
    /// </summary>
    static readonly (string Record, string Field, string Wrong, string Right, string Description)[] Typos =
    [
        ("57771-Newwworld.mod", "description", "Solder drones", "Soldier drones",
            "South Hive soldier drone: \"Solder drones\" becomes \"Soldier drones\" at the start of its description, a typo in the base game that "
            + "no source fixes."),
    ];

    /// <summary>
    /// The file: <paramref name="complete"/> (the sets of <see cref="Complete"/>), then the text sets from <paramref name="leftOut"/> (the sets
    /// left out of the sources' data for their files) and the typo sets.
    /// </summary>
    public static DataFile Build(GameDatabase db, IEnumerable<ChangeSet> leftOut, List<ChangeSet> complete, string generatedFrom)
    {
        var sets = new List<ChangeSet>(complete);
        var dropped = leftOut.SelectMany(c => c.Edits).ToList();
        foreach (var (record, op, field, description) in LeftOutText)
        {
            var source = dropped.Single(e => e.Record == record && e.Op == op && e.Field == field);
            var edit = Copy(source);
            sets.Add(Set(Text, edit, Kinds.Fix, description, "text"));
        }

        foreach (var (record, field, wrong, right, description) in Typos)
        {
            var known = db.Find(record) ?? throw new InvalidOperationException($"typo fix: {record} is not in the base game");
            var expected = RecordValues.Field(known, FieldTypes.String, field);
            string text = expected.Value?.GetString() ?? throw new InvalidOperationException($"typo fix: {record} has no {field}");
            if (!text.Contains(wrong, StringComparison.Ordinal)) throw new InvalidOperationException($"typo fix: {record} {field} lacks '{wrong}'");

            var edit = new Edit
            {
                Op = EditOps.Field,
                Record = record,
                RecordName = known.Name,
                RecordType = known.Type.ToString(),
                FieldType = FieldTypes.String,
                Field = field,
                Expected = expected,
                New = RecordValues.Of(text.Replace(wrong, right, StringComparison.Ordinal)),
            };
            sets.Add(Set(Text, edit, Kinds.Fix, description, "typo"));
        }

        foreach (var set in sets)
        {
            foreach (var e in set.Edits) e.Id = $"{Key}:{EditKeys.Of(e)}";
        }
        return new DataFile
        {
            Source = Key,
            SourceName = Name,
            SourceFile = "",
            GeneratedFrom = generatedFrom,
            LeftOut = [],
            ChangeSets = sets,
        };
    }

    /// <summary>
    /// The sets that make what <paramref name="coverage"/> finds missing of a mod the sources took in: each missing edit, with the mod's own
    /// records it names replaced by the data's records of the same content (<see cref="ModCoverage.Map"/>), one set per record; a set requires the
    /// data's sets adding the records it names. Throws when an edit names a record of the mod the data does not hold.
    /// </summary>
    public static List<ChangeSet> Complete(ModCoverage coverage, Coverage data, GameDatabase db, Func<Edit, string> description,
        Func<Edit, string?> noEffect)
    {
        var sets = new List<ChangeSet>();
        foreach (var s in coverage.Missing)
        {
            var edit = Copy(s.Edit);
            var requires = new SortedSet<string>(StringComparer.Ordinal);
            if (edit.Target is { } target)
            {
                edit.Target = Mapped(target);
                edit.TargetName = db.Find(edit.Target)?.Name ?? data.Added.GetValueOrDefault(edit.Target).Edit?.RecordName;
                if (db.Find(edit.Record) is { } known) edit.Expected = RecordValues.Reference(known, edit.List!, edit.Target);
            }

            if (edit.Content is not null) edit.Content.References = [.. edit.Content.References.Select(r => r with { Target = Mapped(r.Target) })];

            var named = new[] { edit.Target }.Concat(edit.Content?.References.Select(r => r.Target) ?? []).OfType<string>();
            foreach (string id in named)
            {
                if (db.Find(id) is not null) continue;
                if (!data.Added.TryGetValue(id, out var add))
                    throw new InvalidOperationException($"{coverage.Mod}: missing edit {s.Key} names {id}, which neither the base game nor the data holds");
                requires.Add(add.Set.Id);
            }

            edit.NoEffect = noEffect(edit);
            var set = Set(Ai, edit, Kinds.Fix, description(edit), "complete");
            if (requires.Count > 0) set.Requires = [.. requires];
            sets.Add(set);
        }
        return sets;

        string Mapped(string id) => coverage.Map.GetValueOrDefault(id, id);
    }

    /// <summary>
    /// A deep copy of <paramref name="edit"/> (its id is set later).
    /// </summary>
    static Edit Copy(Edit edit) => new()
    {
        Op = edit.Op,
        Record = edit.Record,
        RecordName = edit.RecordName,
        RecordType = edit.RecordType,
        FieldType = edit.FieldType,
        Field = edit.Field,
        List = edit.List,
        Target = edit.Target,
        TargetName = edit.TargetName,
        Instance = edit.Instance,
        Expected = edit.Expected,
        New = edit.New,
        Content = edit.Content is null ? null : new RecordContent
        {
            Fields = [.. edit.Content.Fields],
            References = [.. edit.Content.References.Select(r => r with { })],
            Instances = [.. edit.Content.Instances],
        },
    };

    /// <summary>
    /// A set of one edit: <c>meitou/&lt;category&gt;/&lt;record&gt;/&lt;label&gt;</c>.
    /// </summary>
    static ChangeSet Set(string category, Edit edit, string kind, string description, string label) => new()
    {
        Id = $"{Key}/{ChangeSets.Slug(category)}/{edit.Record}/{label}",
        Source = Key,
        Kind = kind,
        Category = category,
        Description = description,
        Edits = [edit],
    };
}
