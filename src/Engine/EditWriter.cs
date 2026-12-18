using System.Numerics;
using System.Text.Json;
using KenshiPatchesAndFixesMeitou.Model;
using Meitou.Data.Fcs;
using Meitou.Modding;

namespace KenshiPatchesAndFixesMeitou.Engine;

/// <summary>
/// Queues checked edits on the data phase (<see cref="ModDataContext"/>) as .mod-style change records: one per record, reused by every edit of it,
/// so the pass's changes merge as one data file listed after every other would.
/// </summary>
public sealed class EditWriter(ModDataContext context)
{
    /// <summary>
    /// The change record queued for each record.
    /// </summary>
    readonly Dictionary<string, FcsRecord> _records = new(StringComparer.Ordinal);

    /// <summary>
    /// Queues one edit.
    /// </summary>
    public void Write(Edit edit) => Write(edit, edit.New);

    /// <summary>
    /// Queues <paramref name="edit"/> with <paramref name="value"/> as its new value (an edit that builds on another mod's value writes that one's).
    /// </summary>
    public void Write(Edit edit, ValueState value)
    {
        switch (edit.Op)
        {
            case EditOps.AddRecord:
                Add(edit);
                break;
            case EditOps.RemoveRecord:
                Record(edit.Record).Bools[FcsRecord.RemovedKey] = true;
                break;
            case EditOps.Rename:
                Rename(Record(edit.Record), value.Value!.Value.GetString()!);
                break;
            case EditOps.Field:
                SetField(Record(edit.Record), edit.FieldType!, edit.Field!, value.Value!.Value);
                break;
            case EditOps.Reference:
                SetReference(Record(edit.Record), edit.List!, edit.Target!, value);
                break;
            case EditOps.Instance:
                SetInstance(Record(edit.Record), edit.Instance!, value);
                break;
            default:
                throw new ArgumentException($"unknown edit op '{edit.Op}'", nameof(edit));
        }
    }

    /// <summary>
    /// The change record of a loaded record, queued on first use.
    /// </summary>
    FcsRecord Record(string id)
    {
        if (!_records.TryGetValue(id, out var record)) _records[id] = record = context.Edit(id);

        return record;
    }

    /// <summary>
    /// Queues a new record with its whole content.
    /// </summary>
    void Add(Edit edit)
    {
        var record = context.Add(edit.Record, Enum.Parse<FcsRecordType>(edit.RecordType), edit.RecordName);
        _records[edit.Record] = record;
        if (edit.Content is not { } content) return;

        foreach (var f in content.Fields) SetField(record, f.FieldType, f.Field, f.Value);
        foreach (var r in content.References) SetReference(record, r.List, r.Target, new ValueState { State = States.Value, Values = r.Values });
        foreach (var i in content.Instances) SetInstance(record, i.Id, new ValueState { State = States.Value, Placement = i.Placement });
    }

    /// <summary>
    /// Renames a record (flag 2 makes the merge take the name).
    /// </summary>
    static void Rename(FcsRecord record, string name)
    {
        record.Name = name;
        record.Flags |= 2;
    }

    /// <summary>
    /// Sets one field in the table of its type.
    /// </summary>
    static void SetField(FcsRecord record, string type, string field, JsonElement value)
    {
        switch (type)
        {
            case FieldTypes.Bool: record.Bools[field] = value.GetBoolean(); break;
            case FieldTypes.Int: record.Ints[field] = value.GetInt32(); break;
            case FieldTypes.Float: record.Floats[field] = value.GetSingle(); break;
            case FieldTypes.Vec3: record.Vector3S[field] = Vec3(value); break;
            case FieldTypes.Vec4: record.Vector4S[field] = Vec4(value); break;
            case FieldTypes.String: record.Strings[field] = value.GetString()!; break;
            case FieldTypes.Filename: record.Filenames[field] = value.GetString()!; break;
            default: throw new ArgumentException($"unknown field type '{type}'", nameof(type));
        }
    }

    /// <summary>
    /// Adds, re-weights or removes one reference list entry.
    /// </summary>
    static void SetReference(FcsRecord record, string list, string target, ValueState state)
    {
        if (!record.References.TryGetValue(list, out var entries)) record.References[list] = entries = [];

        entries.RemoveAll(r => r.TargetStringId == target);
        entries.Add(state.State == States.Removed ? FcsReference.Removed(target) : new FcsReference(target, state.Values![0], state.Values[1], state.Values[2]));
    }

    /// <summary>
    /// Places, moves or removes one instance (an empty target removes it).
    /// </summary>
    static void SetInstance(FcsRecord record, string id, ValueState state)
    {
        record.Instances.RemoveAll(i => i.Id == id);
        var instance = new FcsInstance { Id = id };
        if (state.State != States.Removed && state.Placement is { } p)
        {
            instance.Target = p.Target;
            instance.Position = new Vector3(p.Position[0], p.Position[1], p.Position[2]);
            instance.Rotation = new Quaternion(p.Rotation[0], p.Rotation[1], p.Rotation[2], p.Rotation[3]);
            instance.States.AddRange(p.States);
        }
        record.Instances.Add(instance);
    }

    /// <summary>
    /// A JSON array of 3 numbers as a vector.
    /// </summary>
    static Vector3 Vec3(JsonElement v) => new(v[0].GetSingle(), v[1].GetSingle(), v[2].GetSingle());

    /// <summary>
    /// A JSON array of 4 numbers as a vector.
    /// </summary>
    static Vector4 Vec4(JsonElement v) => new(v[0].GetSingle(), v[1].GetSingle(), v[2].GetSingle(), v[3].GetSingle());
}
