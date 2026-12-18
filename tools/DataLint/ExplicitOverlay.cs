using KenshiPatchesAndFixesMeitou.Model;
using KenshiPatchesAndFixesMeitou.Rules;
using Meitou.Data;
using Meitou.Data.Fcs;

namespace DataLint;

/// <summary>
/// The base game as the race rules see it in the late pass with every source on: the explicit edits that shape what a rule reaches (entries of the
/// race filters and of <c>lines</c>, and added dialogue records), but not those a rule covers, merged over it in source order. No shipped conflict
/// decision touches these lists, so decisions do not matter here. The engine tests link this file to check that the report names exactly what a
/// run of the mod replaces.
/// </summary>
static class ExplicitOverlay
{
    /// <summary>
    /// The lists that decide a rule's reach.
    /// </summary>
    static readonly string[] Lists = ["my race", "target race", "lines"];

    /// <summary>
    /// Merges <paramref name="sources"/>' explicit edits that shape the rules' reach into <paramref name="db"/>.
    /// </summary>
    public static void Apply(GameDatabase db, IEnumerable<DataFile> sources)
    {
        foreach (var edit in sources.Where(f => f.Source != RuleSets.Source).SelectMany(f => f.ChangeSets).SelectMany(s => s.Edits))
        {
            if (Change(db, edit) is { } change) db.Change(change, "explicit edits");
        }
    }

    /// <summary>
    /// The change record of one edit, or null for an edit that does not shape the rules' reach.
    /// </summary>
    static FcsRecord? Change(GameDatabase db, Edit edit)
    {
        if (edit.Op == EditOps.AddRecord && edit.RecordType is "Dialogue" or "DialogueLine" && db.Find(edit.Record) is null)
        {
            var added = new FcsRecord { StringId = edit.Record, RecordType = Enum.Parse<FcsRecordType>(edit.RecordType), Name = edit.RecordName };
            foreach (var r in edit.Content?.References.Where(r => Lists.Contains(r.List)) ?? [])
                Entries(added, r.List).Add(new FcsReference(r.Target, r.Values[0], r.Values[1], r.Values[2]));
            return added;
        }

        if (edit.Op != EditOps.Reference || !Lists.Contains(edit.List) || RuleSets.Covering(edit) is not null) return null;
        if (db.Find(edit.Record) is not { } known) return null;

        var change = new FcsRecord { StringId = edit.Record, RecordType = known.Type, Name = known.Name, Flags = 1 };
        var entry = edit.New is { State: States.Value, Values: { } v }
            ? new FcsReference(edit.Target!, v[0], v[1], v[2])
            : FcsReference.Removed(edit.Target!);
        Entries(change, edit.List!).Add(entry);
        return change;
    }

    /// <summary>
    /// The record's entries of <paramref name="list"/>, made when missing.
    /// </summary>
    static List<FcsReference> Entries(FcsRecord record, string list)
    {
        if (!record.References.TryGetValue(list, out var entries)) record.References[list] = entries = [];
        return entries;
    }
}
