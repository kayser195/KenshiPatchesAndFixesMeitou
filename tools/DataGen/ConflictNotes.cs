using KenshiPatchesAndFixesMeitou.Model;

namespace DataGen;

/// <summary>
/// How the versions of each conflict differ in play: hand-written for the conflicts found (descriptions only, never values), and worked out for
/// the race weight conflicts, which all have the same shape.
/// </summary>
static class ConflictNotes
{
    /// <summary>
    /// Notes by conflict key, or by key prefix ending in <c>|</c>.
    /// </summary>
    static readonly Dictionary<string, string> ByKey = new(StringComparer.Ordinal)
    {
        ["1532480-rebirth.mod|ref|Leader AI Goals|2590-gamedata.base"] =
            "Raiders running this package (food raids on a town or base). UPK and Shidan keep the food-looting goal at a low weight, so the leader "
            + "seldom picks it over fighting. Crunk removes it, so the raid does not loot food until it has won and its victory package takes over.",
        ["63028-Dialogue.mod|ref|relations|57737-rebirth.mod"] =
            "The Skin Bandits' relation with the Skeleton Legion. UPK removes the base game's entry, so the relation falls back to the two "
            + "factions' default relations; Crunk makes them enemies.",
        ["96147-__Southern hive.mod|field|int:inventory w"] =
            "The Southern Hive King's own inventory width. Both make it bigger, UPK by one column more than Crunk.",
        ["3999-gamedata.base|field|float:faction importance"] =
            "How much harming a Pack Beast angers its owners' faction. Both lower it; Shidan's version removes the relation loss entirely.",
        ["51837-rebirth.mod|ref|weapons|"] =
            "The Swamper Gate Guard's hip weapons. UPK removes them; Shidan keeps them as a chance instead of always.",
        ["53483-Dialogue.mod|field|float:ff"] =
            "A hired gunner's starting Precision Shooting: both raise it, UPK more than Shidan.",
        ["53484-Dialogue.mod|field|float:ff"] =
            "The Sharpshooter hire's starting Precision Shooting: both raise it, UPK more than Shidan.",
        ["53484-Dialogue.mod|field|float:perception"] =
            "The Sharpshooter hire's starting Perception: both raise it, Shidan more than UPK. With the line above, UPK favours Precision "
            + "Shooting and Shidan spreads the points.",
        ["53599-Dialogue.mod|field|float:ff"] =
            "An advanced gunner hire's starting Precision Shooting: both raise it, UPK more than Shidan.",
        ["61994-Dialogue.mod|name"] =
            "Only the campaign's name, shown in the editor and debug views, not to the player in normal play. Both correct it; UPK also fixes "
            + "a capital letter.",
    };

    /// <summary>
    /// The note for <paramref name="conflict"/>: by key, by prefix, or worked out for a race entry; empty when none applies.
    /// </summary>
    public static string For(Conflict conflict)
    {
        if (ByKey.TryGetValue(conflict.Key, out string? note)) return note;

        foreach (var (key, text) in ByKey)
        {
            if (key.EndsWith('|') && conflict.Key.StartsWith(key, StringComparison.Ordinal)) return text;
        }
        return conflict.Key.Contains("|ref|race|", StringComparison.Ordinal) ? Race(conflict) : "";
    }

    /// <summary>
    /// A race entry added with different weights to a character with no races of its own.
    /// </summary>
    static string Race(Conflict conflict)
    {
        if (conflict.Vanilla != "absent") return "";

        return $"{conflict.RecordName} has no race list in the base game, so it takes a race from its faction. Both versions add only this race, "
            + "and a list whose entries are all 0 still uses its first entry, so in the base game both make the character always this race. "
            + "They differ only if another mod adds more races to the list: UPK's weight then competes with them, Shidan's never does.";
    }
}
