namespace KenshiPatchesAndFixesMeitou.Model;

/// <summary>
/// <c>conflicts.json</c>: where two or more source mods disagree, with the player's or maintainer's decision for each, and the report's other lists.
/// Written by <c>tools/DataGen</c>; only the <see cref="Conflict.Decision"/> fields are meant to be edited by hand (the generator keeps them).
/// </summary>
public sealed class ConflictFile
{
    /// <summary>
    /// The format version (<see cref="Formats.Current"/>).
    /// </summary>
    public int Format { get; set; } = Formats.Current;

    /// <summary>
    /// How a decision is written.
    /// </summary>
    public string DecisionHelp { get; set; } = "";

    /// <summary>
    /// The conflicts.
    /// </summary>
    public List<Conflict> Conflicts { get; set; } = [];

    /// <summary>
    /// The records every source edits.
    /// </summary>
    public List<SharedRecord> EditedByAll { get; set; } = [];

    /// <summary>
    /// Edits two or more sources make the same way: merged, nothing to decide.
    /// </summary>
    public List<IdenticalEdit> Identical { get; set; } = [];
}

/// <summary>
/// One record and field (or reference entry, or the record itself) that sources set differently.
/// </summary>
public sealed class Conflict
{
    /// <summary>
    /// The key the engine matches edits on (<see cref="EditKeys"/>).
    /// </summary>
    public string Key { get; set; } = "";

    /// <summary>
    /// The record's string id.
    /// </summary>
    public string Record { get; set; } = "";

    /// <summary>
    /// The record's name.
    /// </summary>
    public string RecordName { get; set; } = "";

    /// <summary>
    /// The record type.
    /// </summary>
    public string RecordType { get; set; } = "";

    /// <summary>
    /// The field, reference entry or <c>record</c>, as text.
    /// </summary>
    public string Field { get; set; } = "";

    /// <summary>
    /// What the field means in the game.
    /// </summary>
    public string Meaning { get; set; } = "";

    /// <summary>
    /// The base game's value, as text.
    /// </summary>
    public string Vanilla { get; set; } = "";

    /// <summary>
    /// How the versions differ in play, in plain English.
    /// </summary>
    public string InTheGame { get; set; } = "";

    /// <summary>
    /// Each source's version.
    /// </summary>
    public List<ConflictVersion> Versions { get; set; } = [];

    /// <summary>
    /// Empty: undecided, every conflicting edit's change set is skipped. A source key: that source's edit is applied and the others' are left out
    /// (the rest of their change sets still apply). <c>vanilla</c>: every source's edit is left out. <c>skip</c>: every change set holding one is
    /// skipped, as when undecided, without the log line calling it undecided.
    /// </summary>
    public string Decision { get; set; } = "";

    /// <summary>
    /// Why the decision was made (the user's decision number from the design report), written by <c>tools/DataGen</c> with the decision; null
    /// when none was recorded. Not read by the engine.
    /// </summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public string? DecisionNote { get; set; }
}

/// <summary>
/// One source's side of a conflict.
/// </summary>
public sealed class ConflictVersion
{
    /// <summary>
    /// The source key.
    /// </summary>
    public string Source { get; set; } = "";

    /// <summary>
    /// The value it sets, as text.
    /// </summary>
    public string Value { get; set; } = "";

    /// <summary>
    /// Whether the source changes the value (false: it lists the record with the base game's value, which in a load order puts it back).
    /// </summary>
    public bool Changes { get; set; }

    /// <summary>
    /// What this version does in the game, in plain English.
    /// </summary>
    public string Effect { get; set; } = "";
}

/// <summary>
/// A record every source edits.
/// </summary>
public sealed record SharedRecord(string Record, string RecordName, string RecordType, int Conflicts);

/// <summary>
/// An edit two or more sources make the same way.
/// </summary>
public sealed record IdenticalEdit(string Key, string RecordName, string RecordType, string Field, string Vanilla, string Value, string[] Sources);
