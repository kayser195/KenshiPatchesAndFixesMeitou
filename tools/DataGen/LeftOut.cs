using KenshiPatchesAndFixesMeitou.Model;

namespace DataGen;

/// <summary>
/// What the data leaves out of the sources' records on purpose, applied to every source's statements (so the conflict report leaves it out too).
/// </summary>
static class LeftOut
{
    /// <summary>
    /// The lines written to the data files and the report.
    /// </summary>
    public static readonly string[] Lines =
    [
        "upk: its Slopeless part ('max slope' on buildings, and 'vertical position tolerance', 'match slope', 'affects footprint', 'above ground', "
            + "'footprint vertical' and 'is door' on the buildings and parts its changelog lists under Slopeless): MeitouBetterBuilding already "
            + "lifts the slope limit and makes these footprint changes itself.",
        "crunk: GLOBAL CONSTANTS 'max faction size', 'max squad size' and 'max squads': Meitou has its own settings for these limits.",
        "upk: Corpse Flies 'cutoff' (left out by user decision): MeitouClient's own 'Quiet corpse flies' setting covers this. "
            + "UPK's other ambient sound cutoffs are kept.",
        "upk: Swamp Turtle 'weapon' entry '_elephant type' (left out by user decision): MeitouClient's 'Swamp turtle attacks' fix covers this. "
            + "UPK's 'attack type' change on the same record is kept (neither the game nor MeitouClient reads that field).",
        "shidan: its copies of records the Unofficial Patches also adds (from Fixed Vanilla Raids, Multirace Bandits and stone camp traders, "
            + "and one unused guard package of its own), with every edit naming them: "
            + "both sources took these mods in, so each would apply twice under two ids. The Unofficial Patches' copies are kept (other installed "
            + "mods name their ids; none names Shidan's).",
        "shidan: its coloured clothes ('dont colorise' turned off on base armour, and the dyed items it adds, with every reference to them): "
            + "MeitouClient's own 'Dye all colourable player gear' setting covers this.",
        "shidan: its race group 'Dead Hive' (listing the Deadhive Prince, Soldier and Worker; left out by user decision, 0.2.1): mods that make the "
            + "Deadhive races playable list them under Hive already, so character creation offered them twice, and as the last group listing them "
            + "it made the game count them as 'Dead Hive' instead of 'Hive', which changes which dialogue lines reach them and what they eat. "
            + "Shidan's other edits of the Deadhive races are kept.",
    ];

    /// <summary>
    /// Shidan's race group "Dead Hive", left out whole (0.2.1, the user's decision, without a setting): it lists the three Deadhive races (Deadhive
    /// Prince <c>18915-small_changes_otto.mod</c>, Deadhive Soldier <c>42031-rebirth.mod</c>, Deadhive Worker <c>42027-rebirth.mod</c>), which mods
    /// such as RecruitPrisoners make playable and put under the base game's Hive group. With this group they showed twice in character creation,
    /// and since the game counts a race as belonging to the last group that lists it, the Deadhive races counted as "Dead Hive" instead of "Hive"
    /// (dialogue race tests and special food read the group). The group is an editor and classification record only: nothing in Shidan's mod, the
    /// other sources or the base game names it, and characters hold a race, never a group. Every statement adding it, changing it or naming it is
    /// dropped (<see cref="Filter"/> checks there is exactly the one that adds it, so a changed id is noticed instead of the group coming back).
    /// </summary>
    public const string DeadHiveGroup = "5008408-Shidan's Tweaks & Fixes.mod";

    /// <summary>
    /// Shidan's statements left out with <see cref="DeadHiveGroup"/>.
    /// </summary>
    public static List<Statement> DeadHive { get; } = [];

    /// <summary>
    /// The heading of the coloured clothes in <see cref="Dropped"/>.
    /// </summary>
    public const string ColouredClothes = "coloured clothes";

    /// <summary>
    /// Shidan's copies of records the Unofficial Patches adds too, each with UPK's copy: both took in Fixed Vanilla Raids (all 18 of its records),
    /// Multirace Bandits and stone camp traders, and both add the same unused Thieves guard package. Shidan's copies and every edit naming them
    /// are left out (<see cref="Duplicates"/>), so nothing applies twice; UPK's ids stay, as other mods in the load order name them. The FVR
    /// copies differ from UPK's only where UPK revised them: 'locked' off on the two raid announcements, 'territorial triggers' off on the two
    /// Tinfist campaigns, and the order of a name.
    /// </summary>
    public static readonly Dictionary<string, string> ShidanCopies = new(StringComparer.Ordinal)
    {
        ["10-Fixed Vanilla Raids.mod"] = "550-Unofficial Patches for Kenshi.mod",
        ["11-Fixed Vanilla Raids.mod"] = "558-Unofficial Patches for Kenshi.mod",
        ["12-Fixed Vanilla Raids.mod"] = "557-Unofficial Patches for Kenshi.mod",
        ["13-Fixed Vanilla Raids.mod"] = "549-Unofficial Patches for Kenshi.mod",
        ["14-Fixed Vanilla Raids.mod"] = "551-Unofficial Patches for Kenshi.mod",
        ["15-Fixed Vanilla Raids.mod"] = "552-Unofficial Patches for Kenshi.mod",
        ["16-Fixed Vanilla Raids.mod"] = "556-Unofficial Patches for Kenshi.mod",
        ["17-Fixed Vanilla Raids.mod"] = "555-Unofficial Patches for Kenshi.mod",
        ["18-Fixed Vanilla Raids.mod"] = "553-Unofficial Patches for Kenshi.mod",
        ["19-Fixed Vanilla Raids.mod"] = "554-Unofficial Patches for Kenshi.mod",
        ["20-Fixed Vanilla Raids.mod"] = "560-Unofficial Patches for Kenshi.mod",
        ["21-Fixed Vanilla Raids.mod"] = "562-Unofficial Patches for Kenshi.mod",
        ["22-Fixed Vanilla Raids.mod"] = "565-Unofficial Patches for Kenshi.mod",
        ["23-Fixed Vanilla Raids.mod"] = "566-Unofficial Patches for Kenshi.mod",
        ["24-Fixed Vanilla Raids.mod"] = "559-Unofficial Patches for Kenshi.mod",
        ["25-Fixed Vanilla Raids.mod"] = "561-Unofficial Patches for Kenshi.mod",
        ["26-Fixed Vanilla Raids.mod"] = "563-Unofficial Patches for Kenshi.mod",
        ["27-Fixed Vanilla Raids.mod"] = "564-Unofficial Patches for Kenshi.mod",
        ["1534015-Multirace Bandits.mod"] = "600-Unofficial Patches for Kenshi.mod",
        ["1535099-stone camp traders.mod"] = "163-Unofficial Patches for Kenshi.mod",
        ["1531768-Shidan's Tweaks & Fixes.mod"] = "168-Unofficial Patches for Kenshi.mod",
    };

    /// <summary>
    /// Shidan's changing statements left out as copies of UPK's records (<see cref="ShidanCopies"/>).
    /// </summary>
    public static List<Statement> Duplicates { get; } = [];

    /// <summary>
    /// The building and part fields Slopeless changes besides <c>max slope</c> (from the Unofficial Patches' changelog).
    /// </summary>
    static readonly HashSet<string> SlopelessFields =
        ["vertical position tolerance", "match slope", "affects footprint", "above ground", "footprint vertical", "is door"];

    /// <summary>
    /// The record names the Unofficial Patches' changelog lists under Slopeless (set before <see cref="Filter"/>).
    /// </summary>
    public static HashSet<string> SlopelessRecords { get; set; } = [];

    /// <summary>
    /// The global constants Meitou has its own settings for.
    /// </summary>
    static readonly HashSet<string> Caps = ["max faction size", "max squad size", "max squads"];

    /// <summary>
    /// Single edits left out by the user's decision, by source and edit id (as in the data files), with the reason. Each must match an edit the source makes, so a
    /// changed id is noticed instead of the edit coming back.
    /// </summary>
    public static readonly (string Source, string EditId, string Reason)[] ByUser =
    [
        ("upk", "upk:95425-sfx.mod|field|float:cutoff",
            "Corpse Flies sound range: MeitouClient's own 'Quiet corpse flies' setting covers it"),
        ("upk", "upk:3988-gamedata.base|ref|weapon|3968-gamedata.base",
            "Swamp Turtle given the '_elephant type' weapon: MeitouClient's 'Swamp turtle attacks' fix covers it"),
    ];

    /// <summary>
    /// The statements <see cref="ByUser"/> left out, with the reason.
    /// </summary>
    public static List<(string Reason, Statement Statement)> LeftOutByUser { get; } = [];

    /// <summary>
    /// The statements left out by a reason that needs them listed (the coloured clothes), with the reason.
    /// </summary>
    public static List<(string Reason, Statement Statement)> Dropped { get; } = [];

    /// <summary>
    /// <paramref name="statements"/> without the left-out ones of <paramref name="source"/>.
    /// </summary>
    public static List<Statement> Filter(string source, List<Statement> statements)
    {
        var coloured = source == "shidan" ? Coloured(statements) : [];
        var byUser = ByUser.Where(u => u.Source == source).ToDictionary(u => u.EditId, u => u.Reason);
        var kept = new List<Statement>();
        foreach (var s in statements)
        {
            if (IsLeftOut(source, s)) continue;

            if (byUser.Remove($"{source}:{s.Key}", out string? reason))
            {
                LeftOutByUser.Add((reason, s));
                continue;
            }

            if (source == "shidan" && (ShidanCopies.ContainsKey(s.Edit.Record) || (s.Edit.Target is { } t && ShidanCopies.ContainsKey(t))))
            {
                if (s.Changes) Duplicates.Add(s);
                continue;
            }

            if (source == "shidan" && (s.Edit.Record == DeadHiveGroup || s.Edit.Target == DeadHiveGroup
                    || (s.Edit.Content is { } dc && dc.References.Any(r => r.Target == DeadHiveGroup))))
            {
                DeadHive.Add(s);
                continue;
            }

            if (coloured.Count > 0 && IsColoured(s, coloured))
            {
                if (s.Changes) Dropped.Add((ColouredClothes, s));
                continue;
            }
            kept.Add(s);
        }

        if (byUser.Count > 0)
            throw new InvalidOperationException($"{source}: edits left out by user decision were not found: {string.Join(", ", byUser.Keys)}");
        foreach (var s in kept.Where(s => s.Edit.Content is { } c && c.References.Any(r => ShidanCopies.ContainsKey(r.Target))))
            throw new InvalidOperationException($"{s.Edit.RecordName} ({s.Edit.Record}) is added naming a left-out copy of a UPK record: decide how to handle it");
        if (source == "shidan" && ShidanCopies.Keys.FirstOrDefault(id => !Duplicates.Any(d => d.Edit.Record == id && d.Edit.Op == EditOps.AddRecord)) is { } gone)
            throw new InvalidOperationException($"shidan no longer adds {gone}: update LeftOut.ShidanCopies");
        if (source == "shidan" && DeadHive.Count(d => d.Edit.Op == EditOps.AddRecord && d.Edit.Record == DeadHiveGroup && d.Edit.RecordType == "RaceGroup") != 1)
            throw new InvalidOperationException($"shidan no longer adds the race group {DeadHiveGroup} ('Dead Hive'): update LeftOut.DeadHiveGroup");
        foreach (var s in kept.Where(s => s.Edit.Content is { } c && c.References.Any(r => coloured.Contains(r.Target))))
            throw new InvalidOperationException($"{s.Edit.RecordName} ({s.Edit.Record}) is added naming a left-out coloured item: decide how to handle it");
        return kept;
    }

    /// <summary>
    /// The records <paramref name="statements"/> add with <c>dont colorise</c> off: Shidan's dyed items.
    /// </summary>
    static HashSet<string> Coloured(List<Statement> statements) =>
    [
        .. statements
            .Where(s => s.Edit.Op == EditOps.AddRecord
                && s.Edit.Content!.Fields.Any(f => f.Field == "dont colorise" && f.FieldType == FieldTypes.Bool && !f.Value.GetBoolean()))
            .Select(s => s.Edit.Record),
    ];

    /// <summary>
    /// Whether a statement is part of the coloured clothes: it turns <c>dont colorise</c> off on a base record, adds or changes a dyed item, or
    /// names one in a reference list.
    /// </summary>
    static bool IsColoured(Statement s, HashSet<string> coloured) =>
        coloured.Contains(s.Edit.Record)
        || (s.Edit.Target is { } t && coloured.Contains(t))
        || (s.Edit.Op == EditOps.Field && s.Edit.Field == "dont colorise" && s.Edit.New.Value is { } v && v.ValueKind == System.Text.Json.JsonValueKind.False);

    /// <summary>
    /// Whether a statement is left out without being listed.
    /// </summary>
    static bool IsLeftOut(string source, Statement s) => source switch
    {
        "upk" => (s.Edit.RecordType == "Building" && s.Edit.Field == "max slope")
            || (s.Edit.RecordType is "Building" or "BuildingPart" && SlopelessFields.Contains(s.Edit.Field ?? "")
                && SlopelessRecords.Contains(Changelog.Norm(s.Edit.RecordName))),
        "crunk" => s.Edit.RecordType == "Constants" && Caps.Contains(s.Edit.Field ?? ""),
        _ => false,
    };
}
