using KenshiPatchesAndFixesMeitou.Model;
using Meitou.Data;

namespace KenshiPatchesAndFixesMeitou.Engine;

/// <summary>
/// The merged game data as this pass sees it: the loaded records, overlaid with what the pass has already queued (queued changes are merged only
/// after the pass), so a later change set is checked against an earlier one's result.
/// </summary>
public sealed class CurrentData(GameDatabase data)
{
    /// <summary>
    /// What this pass has queued, by edit key.
    /// </summary>
    readonly Dictionary<string, ValueState> _queued = new(StringComparer.Ordinal);

    /// <summary>
    /// The current state of what <paramref name="edit"/> changes.
    /// </summary>
    public ValueState Of(Edit edit)
    {
        if (_queued.TryGetValue(EditKeys.Of(edit), out var queued)) return queued;

        var record = Exists(edit.Record) ? data.Find(edit.Record) : null;
        if (edit.Op is EditOps.AddRecord or EditOps.RemoveRecord) return record is null ? RecordValues.Absent : RecordValues.Present;
        if (record is null) return RecordValues.Absent;

        return edit.Op switch
        {
            EditOps.Field => RecordValues.Field(record, edit.FieldType!, edit.Field!),
            EditOps.Reference => RecordValues.Reference(record, edit.List!, edit.Target!),
            EditOps.Instance => RecordValues.Instance(record, edit.Instance!),
            EditOps.Rename => RecordValues.Of(record.Name),
            _ => throw new ArgumentException($"unknown edit op '{edit.Op}'", nameof(edit)),
        };
    }

    /// <summary>
    /// Whether <paramref name="record"/> exists: loaded and not removed by this pass, or added by it.
    /// </summary>
    public bool Exists(string record)
    {
        if (_queued.TryGetValue(EditKeys.Record(record), out var state)) return state.State == States.Present;

        return data.Find(record) is not null;
    }

    /// <summary>
    /// Records that <paramref name="edit"/> was queued.
    /// </summary>
    public void Queued(Edit edit) => Queued(edit, edit.New);

    /// <summary>
    /// Records that <paramref name="edit"/> was queued with <paramref name="value"/>.
    /// </summary>
    public void Queued(Edit edit, ValueState value) => _queued[EditKeys.Of(edit)] = value;
}
