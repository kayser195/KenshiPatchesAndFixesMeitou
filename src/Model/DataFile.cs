using System.Text.Json;
using System.Text.Json.Serialization;

namespace KenshiPatchesAndFixesMeitou.Model;

/// <summary>
/// One source mod's edits as a data file (<c>data/&lt;source&gt;.json</c>), written by <c>tools/DataGen</c> from the source's <c>.mod</c> diffed against
/// the base game: its change sets, each applied all or nothing.
/// </summary>
public sealed class DataFile
{
    /// <summary>
    /// The format version; the engine refuses a file of another one.
    /// </summary>
    public int Format { get; set; } = Formats.Current;

    /// <summary>
    /// The source's short key (<c>crunk</c>, <c>shidan</c>, <c>upk</c>): its settings toggle and the decision value naming it.
    /// </summary>
    public string Source { get; set; } = "";

    /// <summary>
    /// The source mod's name as its authors publish it.
    /// </summary>
    public string SourceName { get; set; } = "";

    /// <summary>
    /// The source mod's data file name (<c>CrunkTweakCompilation.mod</c>), as it would be listed in the load order.
    /// </summary>
    public string SourceFile { get; set; } = "";

    /// <summary>
    /// What the file was generated from: the source file's size and hash, and the base files.
    /// </summary>
    public string GeneratedFrom { get; set; } = "";

    /// <summary>
    /// What the generator left out of the source on purpose, one line each.
    /// </summary>
    public List<string> LeftOut { get; set; } = [];

    /// <summary>
    /// The change sets, in the order they are checked and applied.
    /// </summary>
    public List<ChangeSet> ChangeSets { get; set; } = [];
}

/// <summary>
/// Edits applied together or not at all: one record, or records that need each other (a dialogue and the conditions it gains or loses). A set
/// may need an earlier one (<see cref="ChangeSet.Requires"/>) that adds the records it names.
/// </summary>
public sealed class ChangeSet
{
    /// <summary>
    /// Unique among all data files: <c>&lt;source&gt;/&lt;category&gt;/&lt;first record&gt;</c>.
    /// </summary>
    public string Id { get; set; } = "";

    /// <summary>
    /// The source key (see <see cref="DataFile.Source"/>).
    /// </summary>
    public string Source { get; set; } = "";

    /// <summary>
    /// <c>fix</c>, <c>balance</c> or <c>qol</c> (<see cref="Kinds"/>).
    /// </summary>
    public string Kind { get; set; } = "";

    /// <summary>
    /// The source's own heading the change belongs to (Crunk's description headings: <c>AI</c>, <c>Animals</c> and so on).
    /// </summary>
    public string Category { get; set; } = "";

    /// <summary>
    /// What the change does, from the source's description where it names it.
    /// </summary>
    public string Description { get; set; } = "";

    /// <summary>
    /// The edits.
    /// </summary>
    public List<Edit> Edits { get; set; } = [];

    /// <summary>
    /// Earlier change sets of the same file whose records this one's edits name (a big group split per record: the records the source adds, in a
    /// set of their own). This set applies only after each of them applied or found its records already there; the troubleshooting helper never
    /// turns such a set off on its own. Null when there are none.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public List<string>? Requires { get; set; }

    /// <summary>
    /// The standalone mods (their <c>mods.cfg</c> file names, <c>&lt;name&gt;.mod</c>) that make every edit of this set themselves, under their own
    /// record ids (tools/DataGen's <c>Standalone</c>, checked against those mods' files). While one of them is in the load order the set is left
    /// out (outcome "provided by a mod in your load order"), so the content is not there twice; without them this mod provides it.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public List<string>? ProvidedBy { get; set; }
}

/// <summary>
/// One edit of one record: a field, a reference list entry, an instance, the name, or the record itself added or removed.
/// </summary>
public sealed class Edit
{
    /// <summary>
    /// Unique among all data files: the source key and <see cref="EditKeys.Of"/>.
    /// </summary>
    public string Id { get; set; } = "";

    /// <summary>
    /// What is edited (<see cref="EditOps"/>).
    /// </summary>
    public string Op { get; set; } = "";

    /// <summary>
    /// The record's string id.
    /// </summary>
    public string Record { get; set; } = "";

    /// <summary>
    /// The record's name in the base game (for an added record, its own), for logs and reports.
    /// </summary>
    public string RecordName { get; set; } = "";

    /// <summary>
    /// The record type's name (<c>FcsRecordType</c>).
    /// </summary>
    public string RecordType { get; set; } = "";

    /// <summary>
    /// A field edit's value type (<see cref="FieldTypes"/>).
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? FieldType { get; set; }

    /// <summary>
    /// A field edit's field name.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Field { get; set; }

    /// <summary>
    /// A reference edit's list name.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? List { get; set; }

    /// <summary>
    /// A reference edit's target record.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Target { get; set; }

    /// <summary>
    /// A reference edit's target's name, for logs and reports.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? TargetName { get; set; }

    /// <summary>
    /// An instance edit's instance id.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Instance { get; set; }

    /// <summary>
    /// What the merged data must hold before the edit (the base game's value): checked before the change set is applied.
    /// </summary>
    public ValueState Expected { get; set; } = new();

    /// <summary>
    /// What the edit makes it.
    /// </summary>
    public ValueState New { get; set; } = new();

    /// <summary>
    /// An added record's content.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public RecordContent? Content { get; set; }

    /// <summary>
    /// Set when the edit changes nothing under MeitouClient: why (a field neither the game nor MeitouClient reads, for example). It is still
    /// applied, for the original's sake; the troubleshooting helper never spends a step on a set holding only such edits.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? NoEffect { get; set; }

    /// <summary>
    /// Other values the edit builds on, besides the base game's <see cref="Expected"/>: a named mod's value for the field and what the edit makes
    /// of it (Storage Amount Doubled's doubling on top of Forgotten Buildings' storage values). The check takes the first of
    /// <see cref="Expected"/> and these whose value the merged data holds, and writes that one's new value; a field holding one of the new
    /// values counts as already present; any other value skips the set as for any edit. Fixed values, written by DataGen: nothing is computed
    /// at run time. Null for an ordinary edit.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public List<BuildsOn>? BuildsOn { get; set; }

    /// <summary>
    /// Every (expected, new) pair the edit accepts: the base game's first, then <see cref="BuildsOn"/>.
    /// </summary>
    public IEnumerable<(ValueState Expected, ValueState New, string? Mod)> Starts()
    {
        yield return (Expected, New, null);
        foreach (var b in BuildsOn ?? []) yield return (b.Expected, b.New, b.Mod);
    }
}

/// <summary>
/// A value an edit builds on (<see cref="Edit.BuildsOn"/>): the mod that sets it, the value, and what the edit makes it.
/// </summary>
public sealed class BuildsOn
{
    /// <summary>
    /// The mod whose value this is (its file name), for the log and the reports.
    /// </summary>
    public string Mod { get; set; } = "";

    /// <summary>
    /// The value that mod sets.
    /// </summary>
    public ValueState Expected { get; set; } = new();

    /// <summary>
    /// What the edit makes of it.
    /// </summary>
    public ValueState New { get; set; } = new();
}

/// <summary>
/// A value as found in or written to the data: absent, a value, or for a record present or removed.
/// </summary>
public sealed class ValueState
{
    /// <summary>
    /// <see cref="States"/>: <c>absent</c>, <c>value</c>, <c>present</c> or <c>removed</c>.
    /// </summary>
    public string State { get; set; } = States.Absent;

    /// <summary>
    /// A field's value (bool, number, string, or an array of 3 or 4 numbers for a vector), or a name.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public JsonElement? Value { get; set; }

    /// <summary>
    /// A reference's three values.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int[]? Values { get; set; }

    /// <summary>
    /// An instance's placement.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public InstanceValue? Placement { get; set; }
}

/// <summary>
/// An added record's whole content.
/// </summary>
public sealed class RecordContent
{
    /// <summary>
    /// Its fields.
    /// </summary>
    public List<FieldValue> Fields { get; set; } = [];

    /// <summary>
    /// Its reference list entries.
    /// </summary>
    public List<ReferenceValue> References { get; set; } = [];

    /// <summary>
    /// Its instances.
    /// </summary>
    public List<InstanceEntry> Instances { get; set; } = [];
}

/// <summary>
/// One field of an added record.
/// </summary>
public sealed record FieldValue(string FieldType, string Field, JsonElement Value);

/// <summary>
/// One reference list entry of an added record.
/// </summary>
public sealed record ReferenceValue(string List, string Target, int[] Values);

/// <summary>
/// One instance of an added record.
/// </summary>
public sealed record InstanceEntry(string Id, InstanceValue Placement);

/// <summary>
/// An instance's target, position, rotation (x, y, z, w) and states.
/// </summary>
public sealed record InstanceValue(string Target, float[] Position, float[] Rotation, string[] States);

/// <summary>
/// The format version of the data and conflict files.
/// </summary>
public static class Formats
{
    /// <summary>
    /// The version this build reads and writes.
    /// </summary>
    public const int Current = 1;

    /// <summary>
    /// The JSON form of both files: camelCase, indented.
    /// </summary>
    public static readonly JsonSerializerOptions Json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };
}

/// <summary>
/// The edit operations.
/// </summary>
public static class EditOps
{
    /// <summary>
    /// A field set to a value.
    /// </summary>
    public const string Field = "field";

    /// <summary>
    /// A reference list entry added, re-weighted or removed.
    /// </summary>
    public const string Reference = "reference";

    /// <summary>
    /// An instance added, moved or removed.
    /// </summary>
    public const string Instance = "instance";

    /// <summary>
    /// The record renamed.
    /// </summary>
    public const string Rename = "rename";

    /// <summary>
    /// A new record added with its content.
    /// </summary>
    public const string AddRecord = "addRecord";

    /// <summary>
    /// A record removed.
    /// </summary>
    public const string RemoveRecord = "removeRecord";
}

/// <summary>
/// The <see cref="ValueState.State"/> values.
/// </summary>
public static class States
{
    /// <summary>
    /// The field, entry, instance or record is not there.
    /// </summary>
    public const string Absent = "absent";

    /// <summary>
    /// The field, entry, instance or name has <see cref="ValueState.Value"/>, <see cref="ValueState.Values"/> or <see cref="ValueState.Placement"/>.
    /// </summary>
    public const string Value = "value";

    /// <summary>
    /// The record is there.
    /// </summary>
    public const string Present = "present";

    /// <summary>
    /// The entry, instance or record is taken out.
    /// </summary>
    public const string Removed = "removed";
}

/// <summary>
/// The field value types, named after <c>FcsRecord</c>'s tables.
/// </summary>
public static class FieldTypes
{
    /// <summary>
    /// <c>Bools</c>.
    /// </summary>
    public const string Bool = "bool";

    /// <summary>
    /// <c>Ints</c>.
    /// </summary>
    public const string Int = "int";

    /// <summary>
    /// <c>Floats</c>.
    /// </summary>
    public const string Float = "float";

    /// <summary>
    /// <c>Vector3S</c>.
    /// </summary>
    public const string Vec3 = "vec3";

    /// <summary>
    /// <c>Vector4S</c>.
    /// </summary>
    public const string Vec4 = "vec4";

    /// <summary>
    /// <c>Strings</c>.
    /// </summary>
    public const string String = "string";

    /// <summary>
    /// <c>Filenames</c>.
    /// </summary>
    public const string Filename = "filename";
}

/// <summary>
/// The change kinds, each with its settings toggle.
/// </summary>
public static class Kinds
{
    /// <summary>
    /// A bug fix.
    /// </summary>
    public const string Fix = "fix";

    /// <summary>
    /// A gameplay or balance change.
    /// </summary>
    public const string Balance = "balance";

    /// <summary>
    /// A quality-of-life or presentation change.
    /// </summary>
    public const string Qol = "qol";
}

/// <summary>
/// The key naming what an edit or conflict is about, shared by the generator and the engine so decisions match edits.
/// </summary>
public static class EditKeys
{
    /// <summary>
    /// The key of one edit: <c>record|field|type:name</c>, <c>record|ref|list|target</c>, <c>record|inst|id</c>, <c>record|name</c> or
    /// <c>record|record</c> (added or removed).
    /// </summary>
    public static string Of(Edit edit) => edit.Op switch
    {
        EditOps.Field => Field(edit.Record, edit.FieldType!, edit.Field!),
        EditOps.Reference => Reference(edit.Record, edit.List!, edit.Target!),
        EditOps.Instance => $"{edit.Record}|inst|{edit.Instance}",
        EditOps.Rename => $"{edit.Record}|name",
        _ => Record(edit.Record),
    };

    /// <summary>
    /// A field's key.
    /// </summary>
    public static string Field(string record, string fieldType, string field) => $"{record}|field|{fieldType}:{field}";

    /// <summary>
    /// A reference entry's key.
    /// </summary>
    public static string Reference(string record, string list, string target) => $"{record}|ref|{list}|{target}";

    /// <summary>
    /// The key of the record's existence (added or removed).
    /// </summary>
    public static string Record(string record) => $"{record}|record";
}
