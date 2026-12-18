using System.Globalization;
using System.Text.Json;
using Meitou.Data;
using Meitou.Data.Fcs;

namespace KenshiPatchesAndFixesMeitou.Model;

/// <summary>
/// Values of merged records (<see cref="GameRecord"/>) as <see cref="ValueState"/>s, and their comparison: shared by the generator (which records
/// the base game's values) and the engine (which checks the merged data against them), so both read a value the same way.
/// </summary>
public static class RecordValues
{
    #region Reading

    /// <summary>
    /// A value's JSON form (a float as the shortest text that reads back to the same float).
    /// </summary>
    public static JsonElement Json<T>(T value) => JsonSerializer.SerializeToElement(value, Formats.Json);

    /// <summary>
    /// A name or string as a value.
    /// </summary>
    public static ValueState Of(string text) => new() { State = States.Value, Value = Json(text) };

    /// <summary>
    /// A record's field of <paramref name="type"/> (<see cref="FieldTypes"/>), or absent.
    /// </summary>
    public static ValueState Field(GameRecord r, string type, string field)
    {
        JsonElement? value = type switch
        {
            FieldTypes.Bool => r.Bools.TryGetValue(field, out var b) ? Json(b) : null,
            FieldTypes.Int => r.Ints.TryGetValue(field, out var i) ? Json(i) : null,
            FieldTypes.Float => r.Floats.TryGetValue(field, out var f) ? Json(f) : null,
            FieldTypes.Vec3 => r.Vector3S.TryGetValue(field, out var v) ? Json(new[] { v.X, v.Y, v.Z }) : null,
            FieldTypes.Vec4 => r.Vector4S.TryGetValue(field, out var w) ? Json(new[] { w.X, w.Y, w.Z, w.W }) : null,
            FieldTypes.String => r.Strings.TryGetValue(field, out var s) ? Json(s) : null,
            FieldTypes.Filename => r.Filenames.TryGetValue(field, out var n) ? Json(n) : null,
            _ => throw new ArgumentException($"unknown field type '{type}'", nameof(type)),
        };
        return value is null ? Absent : new() { State = States.Value, Value = value };
    }

    /// <summary>
    /// A record's entry for <paramref name="target"/> in <paramref name="list"/> (the first, if listed twice), or absent.
    /// </summary>
    public static ValueState Reference(GameRecord r, string list, string target)
    {
        foreach (var x in r.GetReferences(list))
        {
            if (x.TargetStringId == target) return new() { State = States.Value, Values = [x.Values.Value0, x.Values.Value1, x.Values.Value2] };
        }
        return Absent;
    }

    /// <summary>
    /// A record's instance, or absent.
    /// </summary>
    public static ValueState Instance(GameRecord r, string id)
    {
        if (!r.Instances.TryGetValue(id, out var i) || i.IsCleared) return Absent;

        var placement = new InstanceValue(i.Target, [i.Position.X, i.Position.Y, i.Position.Z],
            [i.Rotation.X, i.Rotation.Y, i.Rotation.Z, i.Rotation.W], [.. i.States]);
        return new() { State = States.Value, Placement = placement };
    }

    /// <summary>
    /// A data file instance's placement.
    /// </summary>
    public static InstanceValue Placement(FcsInstance i) =>
        new(i.Target, [i.Position.X, i.Position.Y, i.Position.Z], [i.Rotation.X, i.Rotation.Y, i.Rotation.Z, i.Rotation.W], [.. i.States]);

    /// <summary>
    /// A new absent state.
    /// </summary>
    public static ValueState Absent => new() { State = States.Absent };

    /// <summary>
    /// A new present state.
    /// </summary>
    public static ValueState Present => new() { State = States.Present };

    #endregion

    #region Comparing and text

    /// <summary>
    /// Whether two states hold the same thing; a removed entry, instance or record is the same as an absent one. Values compare by their JSON text,
    /// which for a float read back from a data file is the text the generator wrote for it.
    /// </summary>
    public static bool Same(ValueState a, ValueState b) => Text(a) == Text(b);

    /// <summary>
    /// A state as short text: <c>absent</c>, <c>present</c>, the value, the three reference values, or the placement.
    /// </summary>
    public static string Text(ValueState s)
    {
        if (s.State is States.Absent or States.Removed) return "absent";
        if (s.State == States.Present) return "present";
        if (s.Values is { } v) return "entry " + string.Join(" ", v.Select(x => x.ToString(CultureInfo.InvariantCulture)));
        if (s.Placement is { } p) return $"{p.Target} at {Floats(p.Position)} rot {Floats(p.Rotation)} [{string.Join("|", p.States)}]";

        return s.Value is { } value ? Canonical(value) : "?";
    }

    /// <summary>
    /// A JSON value's text written again by the same serializer, so a value read from a file and one read from the data compare equal.
    /// </summary>
    static string Canonical(JsonElement value) => value.ValueKind switch
    {
        JsonValueKind.Number when IsWhole(value) => value.GetInt64().ToString(CultureInfo.InvariantCulture),
        JsonValueKind.Number => Json(value.GetSingle()).GetRawText(),
        JsonValueKind.Array => "[" + string.Join(",", value.EnumerateArray().Select(Canonical)) + "]",
        _ => value.GetRawText(),
    };

    /// <summary>
    /// Whether a number is written as a whole number (no point or exponent) that fits a long.
    /// </summary>
    static bool IsWhole(JsonElement value) => value.GetRawText().IndexOfAny(['.', 'e', 'E']) < 0 && value.TryGetInt64(out _);

    /// <summary>
    /// Floats as comma-separated invariant text.
    /// </summary>
    static string Floats(float[] values) => string.Join(",", values.Select(f => f.ToString("R", CultureInfo.InvariantCulture)));

    #endregion
}
