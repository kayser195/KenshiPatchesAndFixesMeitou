using System.Text.Json;
using KenshiPatchesAndFixesMeitou.Model;
using Meitou.Data;
using Meitou.Data.Fcs;

namespace DataGen;

/// <summary>
/// One thing a source mod's file says about one record (a field, a reference entry, an instance, the name, or the record added or removed), as an
/// <see cref="Edit"/> against the base game: <see cref="Changes"/> is false when the file lists the base game's value again.
/// </summary>
sealed record Statement(string Source, Edit Edit, bool Changes)
{
    /// <summary>
    /// What the statement is about (<see cref="EditKeys.Of"/>).
    /// </summary>
    public string Key { get; } = EditKeys.Of(Edit);
}

/// <summary>
/// Reads a source mod's records against the merged base game (<see cref="GameDatabase"/>) into <see cref="Statement"/>s, the later of two
/// statements about the same thing winning as in the game's merge.
/// </summary>
static class Statements
{
    #region Records

    /// <summary>
    /// Every statement of <paramref name="file"/>, keyed and in file order.
    /// </summary>
    public static List<Statement> Read(string source, FcsFile file, GameDatabase db)
    {
        var byKey = new Dictionary<string, Statement>(StringComparer.Ordinal);
        foreach (var record in file.Records)
        {
            foreach (var edit in Of(record, db))
            {
                var statement = new Statement(source, edit, !RecordValues.Same(edit.Expected, edit.New));
                byKey.Remove(statement.Key);
                byKey[statement.Key] = statement;
            }
        }
        return [.. byKey.Values];
    }

    /// <summary>
    /// What one record of a file says: an added record whole, a removal, or its fields, entries, instances and name against the base record.
    /// </summary>
    static IEnumerable<Edit> Of(FcsRecord record, GameDatabase db)
    {
        var known = db.Find(record.StringId);
        if (known is null)
        {
            if (!record.IsRemoved) yield return Added(record);
            yield break;
        }

        if (record.IsRemoved)
        {
            yield return Removed(record, known);
            yield break;
        }

        if (record.IsRenamed && record.Name != known.Name) yield return Renamed(record, known);
        foreach (var edit in FieldEdits(record, known)) yield return edit;
        foreach (var edit in ReferenceEdits(record, known, db)) yield return edit;
        foreach (var edit in InstanceEdits(record, known)) yield return edit;
    }

    /// <summary>
    /// A record the base game does not have.
    /// </summary>
    static Edit Added(FcsRecord record)
    {
        var content = new RecordContent();
        foreach (var (type, field, value) in Fields(record)) content.Fields.Add(new(type, field, value));
        foreach (var (list, refs) in record.References)
        {
            foreach (var r in refs.Where(r => !r.IsRemoved)) content.References.Add(new(list, r.TargetStringId, [r.Value0, r.Value1, r.Value2]));
        }

        foreach (var i in record.Instances.Where(i => !i.IsRemoved)) content.Instances.Add(new(i.Id, RecordValues.Placement(i)));

        var edit = Base(EditOps.AddRecord, record.StringId, record.Name, record.RecordType);
        edit.Expected = new() { State = States.Absent };
        edit.New = new() { State = States.Present };
        edit.Content = content;
        return edit;
    }

    /// <summary>
    /// A base record the file removes.
    /// </summary>
    static Edit Removed(FcsRecord record, GameRecord known)
    {
        var edit = Base(EditOps.RemoveRecord, record.StringId, known.Name, known.Type);
        edit.Expected = new() { State = States.Present };
        edit.New = new() { State = States.Removed };
        return edit;
    }

    /// <summary>
    /// A base record the file renames.
    /// </summary>
    static Edit Renamed(FcsRecord record, GameRecord known)
    {
        var edit = Base(EditOps.Rename, record.StringId, known.Name, known.Type);
        edit.Expected = RecordValues.Of(known.Name);
        edit.New = RecordValues.Of(record.Name);
        return edit;
    }

    /// <summary>
    /// An edit of <paramref name="op"/> on a record, without values.
    /// </summary>
    static Edit Base(string op, string record, string name, FcsRecordType type) =>
        new() { Op = op, Record = record, RecordName = name, RecordType = type.ToString() };

    #endregion

    #region Fields, references and instances

    /// <summary>
    /// The record's fields against the base record's.
    /// </summary>
    static IEnumerable<Edit> FieldEdits(FcsRecord record, GameRecord known)
    {
        foreach (var (type, field, value) in Fields(record))
        {
            var edit = Base(EditOps.Field, record.StringId, known.Name, known.Type);
            edit.FieldType = type;
            edit.Field = field;
            edit.Expected = RecordValues.Field(known, type, field);
            edit.New = new() { State = States.Value, Value = value };
            yield return edit;
        }
    }

    /// <summary>
    /// The record's reference entries against the base record's (an entry removed that the base record lacks is no change).
    /// </summary>
    static IEnumerable<Edit> ReferenceEdits(FcsRecord record, GameRecord known, GameDatabase db)
    {
        foreach (var (list, refs) in record.References)
        {
            foreach (var r in refs)
            {
                var edit = Base(EditOps.Reference, record.StringId, known.Name, known.Type);
                edit.List = list;
                edit.Target = r.TargetStringId;
                edit.TargetName = db.Find(r.TargetStringId)?.Name;
                edit.Expected = RecordValues.Reference(known, list, r.TargetStringId);
                edit.New = r.IsRemoved ? new() { State = States.Removed } : new() { State = States.Value, Values = [r.Value0, r.Value1, r.Value2] };
                yield return edit;
            }
        }
    }

    /// <summary>
    /// The record's instances against the base record's.
    /// </summary>
    static IEnumerable<Edit> InstanceEdits(FcsRecord record, GameRecord known)
    {
        foreach (var i in record.Instances)
        {
            var edit = Base(EditOps.Instance, record.StringId, known.Name, known.Type);
            edit.Instance = i.Id;
            edit.Expected = RecordValues.Instance(known, i.Id);
            edit.New = i.IsRemoved ? new() { State = States.Removed } : new() { State = States.Value, Placement = RecordValues.Placement(i) };
            yield return edit;
        }
    }

    /// <summary>
    /// A file record's fields with their type and JSON value (the removal flag left out).
    /// </summary>
    static IEnumerable<(string Type, string Field, JsonElement Value)> Fields(FcsRecord r)
    {
        foreach (var (k, v) in r.Bools.Where(b => b.Key != FcsRecord.RemovedKey)) yield return (FieldTypes.Bool, k, RecordValues.Json(v));
        foreach (var (k, v) in r.Ints) yield return (FieldTypes.Int, k, RecordValues.Json(v));
        foreach (var (k, v) in r.Floats) yield return (FieldTypes.Float, k, RecordValues.Json(v));
        foreach (var (k, v) in r.Vector3S) yield return (FieldTypes.Vec3, k, RecordValues.Json(new[] { v.X, v.Y, v.Z }));
        foreach (var (k, v) in r.Vector4S) yield return (FieldTypes.Vec4, k, RecordValues.Json(new[] { v.X, v.Y, v.Z, v.W }));
        foreach (var (k, v) in r.Strings) yield return (FieldTypes.String, k, RecordValues.Json(v));
        foreach (var (k, v) in r.Filenames) yield return (FieldTypes.Filename, k, RecordValues.Json(v));
    }

    #endregion
}
