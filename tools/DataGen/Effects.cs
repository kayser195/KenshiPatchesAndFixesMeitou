using KenshiPatchesAndFixesMeitou.Model;

namespace DataGen;

/// <summary>
/// Plain-English text for the conflict report: what a field or list means in the game, and what one source's version does.
/// </summary>
static class Effects
{
    #region Meanings

    /// <summary>
    /// What a field or reference list does in the game, by name (hand-written for the fields the conflicts touch).
    /// </summary>
    static readonly Dictionary<string, string> Meanings = new(StringComparer.Ordinal)
    {
        ["Leader AI Goals"] = "the goals the squad leader picks from; an entry's values are the hours it applies (start, end) and its weight x 100 "
            + "(0 meaning 100)",
        ["Squad AI Goals"] = "the goals every member of the squad picks from (values as for Leader AI Goals)",
        ["relations"] = "how this faction regards another at game start: the first value is the relation, -100 (at war) to 100 (allied); "
            + "without an entry, the lower of the two factions' default relations applies",
        ["inventory w"] = "the width of the character's own inventory grid, in slots",
        ["inventory h"] = "the height of the character's own inventory grid, in slots",
        ["race"] = "the races the character can spawn as, drawn by weight (the first value); an empty list means the faction's races; a list "
            + "with no entry above 0 always gives its first entry",
        ["weapons"] = "the weapons the character can spawn with; the values are: listed (above 0), carried on the back (1) or hip (0), and the "
            + "chance in percent (0 meaning 100)",
        ["ff"] = "the Precision Shooting skill (STAT_FRIENDLY_FIRE: fewer shots hitting allies) the template starts with",
        ["perception"] = "the Perception skill (ranged accuracy) the template starts with",
        ["clothing"] = "the clothing and armour the character can spawn with; the values are the chance and the quality range",
        ["inventory"] = "the items the character spawns carrying",
        ["faction importance"] = "how much the faction cares about this character (0: harming them does not anger the faction)",
        ["stats"] = "the stats template the character spawns with",
        ["name"] = "the name shown in the game",
        ["conditions"] = "conditions that must all hold for this dialogue line to be said",
        ["effects"] = "what happens when this dialogue line is said",
        ["target race"] = "the races this line is said to; an empty list means everyone",
        ["coexistence"] = "factions this faction shares towns and roads with without fighting",
        ["no-go zones"] = "world zones the faction's squads do not travel to",
        ["regenerates"] = "whether the squad respawns after it is wiped out",
        ["AI packages"] = "the AI packages the squad runs",
        ["vendors"] = "the shop stock lists the squad sells from",
        ["items"] = "the items the vendor sells; the values are the chance and amounts",
    };

    /// <summary>
    /// What the field or list of <paramref name="edit"/> does in the game, or a generic line when it is not in <see cref="Meanings"/>.
    /// </summary>
    public static string Meaning(Edit edit)
    {
        string name = edit.Field ?? edit.List ?? (edit.Op == EditOps.Rename ? "name" : "");
        if (Meanings.TryGetValue(name, out string? meaning)) return meaning;

        return edit.Op switch
        {
            EditOps.RemoveRecord or EditOps.AddRecord => "whether the record exists",
            EditOps.Reference => $"the '{edit.List}' list of this {edit.RecordType}",
            EditOps.Instance => "a placed object of this record",
            _ => $"the '{name}' setting of this {edit.RecordType}",
        };
    }

    #endregion

    #region Versions

    /// <summary>
    /// The field or entry as text: <c>field 'x' (float)</c>, <c>list 'x' entry 'target'</c>.
    /// </summary>
    public static string FieldText(Edit e) => e.Op switch
    {
        EditOps.Field => $"field '{e.Field}' ({e.FieldType})",
        EditOps.Reference => $"list '{e.List}' entry {Target(e)}",
        EditOps.Instance => $"instance '{e.Instance}'",
        EditOps.Rename => "name",
        _ => "the record itself",
    };

    /// <summary>
    /// What one source's statement does.
    /// </summary>
    public static string Of(Statement s)
    {
        var e = s.Edit;
        if (!s.Changes) return Keeps(e);

        return e.Op switch
        {
            EditOps.Field => $"Sets {e.Field} on {e.RecordName} to {RecordValues.Text(e.New)} (base game {RecordValues.Text(e.Expected)}).",
            EditOps.Reference => Reference(e),
            EditOps.Instance => e.New.State == States.Removed ? $"Removes the placed object {e.Instance}." : $"Places {e.Instance} as {RecordValues.Text(e.New)}.",
            EditOps.Rename => $"Renames {e.RecordName} to {RecordValues.Text(e.New)}.",
            EditOps.RemoveRecord => "Deletes the record.",
            _ => "Adds the record.",
        };
    }

    /// <summary>
    /// A statement that lists the base game's value again.
    /// </summary>
    static string Keeps(Edit e) => e.Op == EditOps.Reference && e.Expected.State == States.Absent
        ? $"Leaves {Target(e)} out of {e.List}, as the base game has it (lists it as removed)."
        : $"Keeps the base game's {FieldText(e)} ({RecordValues.Text(e.Expected)}): listing it again puts the base value back if loaded after the others.";

    /// <summary>
    /// A changed reference entry.
    /// </summary>
    static string Reference(Edit e)
    {
        if (e.New.State == States.Removed) return $"Removes {Target(e)} from {e.RecordName}'s {e.List}{Removal(e.List!)}.";
        if (e.Expected.State == States.Absent) return $"Adds {Target(e)} to {e.RecordName}'s {e.List}: {Entry(e.List!, e.New.Values!)}.";

        return $"Changes {Target(e)} in {e.RecordName}'s {e.List} to {Entry(e.List!, e.New.Values!)} "
            + $"(base game {Entry(e.List!, e.Expected.Values!)}).";
    }

    /// <summary>
    /// What taking an entry out of <paramref name="list"/> leaves.
    /// </summary>
    static string Removal(string list) => list switch
    {
        "relations" => ": the relation falls back to the lower of the two factions' default relations",
        "Leader AI Goals" or "Squad AI Goals" => ": the squad no longer pursues that goal",
        "weapons" => ": the character never spawns with it",
        _ => "",
    };

    /// <summary>
    /// An entry's three values read as <paramref name="list"/> uses them.
    /// </summary>
    static string Entry(string list, int[] v) => list switch
    {
        "Leader AI Goals" or "Squad AI Goals" => $"hours {v[0]}-{v[1]}, weight {(v[2] == 0 ? 1 : v[2] * 0.01):0.##}",
        "weapons" => $"{(v[2] == 0 ? 100 : v[2])}% chance, on the {(v[1] != 0 ? "back" : "hip")}",
        "race" => v[0] > 0 ? $"weight {v[0]}" : "weight 0 (not drawn, but as the only entry it is still the one used)",
        "relations" => $"relation {v[0]}",
        _ => $"values {v[0]} {v[1]} {v[2]}",
    };

    /// <summary>
    /// A reference target as <c>'name' (id)</c>.
    /// </summary>
    static string Target(Edit e) => e.TargetName is { Length: > 0 } name ? $"'{name}' ({e.Target})" : $"({e.Target})";

    #endregion
}
