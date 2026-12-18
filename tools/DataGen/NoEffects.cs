using KenshiPatchesAndFixesMeitou.Model;

namespace DataGen;

/// <summary>
/// The edits that change nothing under MeitouClient (a field neither the game nor MeitouClient reads, or a record nothing names): kept, as the
/// sources make them, but marked (<see cref="Edit.NoEffect"/>) so the README and the troubleshooting helper can tell. A set holding only such
/// edits is never a step of the helper.
/// </summary>
static class NoEffects
{
    /// <summary>
    /// Edit id, and why it does nothing.
    /// </summary>
    public static readonly (string EditId, string Why)[] All =
    [
        ("upk:1532662-rebirth.mod|field|bool:for enemies",
            "Dialogue 'for enemies' is read neither by the game nor by MeitouClient."),
        ("upk:3988-gamedata.base|field|int:attack type",
            "Character 'attack type' is read neither by the game nor by MeitouClient (the turtle's attack is fixed by MeitouClient's own setting)."),
        ("upk:1533723-__world reactios swamp.mod|field|string:unexplored name",
            "An override town's 'unexplored name' is not used: MeitouClient keeps the original town's when the override replaces it."),
        ("upk:96079-__Southern hive.mod|field|bool:clears existing jobs",
            "AI package 'clears existing jobs' is not read by MeitouClient."),
        ("upk:168-Unofficial Patches for Kenshi.mod|record",
            "No record names this AI package (in the Unofficial Patches, Shidan's or the base game)."),
        ("shidan:1551-gamedata.base|ref|announcement dialogue|1552-gamedata.base",
            "Character 'announcement dialogue' is read neither by the game nor by MeitouClient."),
        ("crunk:62171-Dialogue.mod|ref|victory AI leader|16-AIFixes.mod", "Campaign 'victory AI leader' is read neither by the game nor by MeitouClient."),
        ("crunk:62171-Dialogue.mod|ref|victory AI leader|RETREAT_AND_REFRESH", "Campaign 'victory AI leader' is read neither by the game nor by MeitouClient."),
        ("crunk:64204-Dialogue.mod|ref|victory AI leader|16-AIFixes.mod", "Campaign 'victory AI leader' is read neither by the game nor by MeitouClient."),
        ("crunk:64204-Dialogue.mod|ref|victory AI leader|RETREAT_AND_REFRESH", "Campaign 'victory AI leader' is read neither by the game nor by MeitouClient."),
    ];

    /// <summary>
    /// Marks the edits of <paramref name="sets"/> (one source's) that <see cref="All"/> names; every entry of the source must be found.
    /// </summary>
    public static void Mark(string source, List<ChangeSet> sets, IEnumerable<(string EditId, string Why)> extra)
    {
        var wanted = All.Concat(extra).Where(n => n.EditId.StartsWith(source + ":", StringComparison.Ordinal))
            .ToDictionary(n => n.EditId, n => n.Why, StringComparer.Ordinal);
        foreach (var edit in sets.SelectMany(s => s.Edits))
        {
            if (wanted.Remove(edit.Id, out string? why)) edit.NoEffect = why;
        }
        if (wanted.Count > 0) throw new InvalidOperationException($"{source}: no-effect edits not found: {string.Join(", ", wanted.Keys)}");
    }
}
