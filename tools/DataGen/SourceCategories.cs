using KenshiPatchesAndFixesMeitou.Model;
using Meitou.Data;
using Meitou.Data.Fcs;

namespace DataGen;

/// <summary>
/// Sorts the Unofficial Patches' and Shidan's edits under headings, with a description each. Neither Workshop page could be read when this was
/// written, and neither .mod's own description lists its changes, so the headings are each mod's own Workshop tags (from its <c>.info</c> file)
/// and the descriptions come from the Unofficial Patches' <c>Changelog.txt</c> (with <c>Credits.txt</c>'s authors), which itemises its own
/// changes and the parts of Shidan's it took in, and from the sub-mods Shidan's description names. Like <see cref="CrunkCategories"/>, this decides
/// grouping and labels only, never a value.
/// </summary>
static class SourceCategories
{
    #region Headings

    /// <summary>
    /// The Unofficial Patches' Workshop tags, used as its headings.
    /// </summary>
    public static readonly string[] UpkHeadings =
        ["Buildings", "Characters", "Clothing/Armour", "Environment/Map", "Factions", "Gameplay", "Graphical", "Items/Weapons", "Races", "Research"];

    /// <summary>
    /// Shidan's headings: "NPC gear" (its equipment spread over hundreds of NPCs, behind one toggle) first, then its Workshop tags.
    /// </summary>
    public static readonly string[] ShidanHeadings =
        [ShidanNpcGear, "Buildings", "Characters", "Clothing/Armour", "Factions", "Gameplay", "Items/Weapons", "Research"];

    /// <summary>
    /// The heading of Shidan's NPC equipment.
    /// </summary>
    public const string ShidanNpcGear = "NPC gear";

    /// <summary>
    /// The CHARACTER lists that hold an NPC's equipment.
    /// </summary>
    static readonly HashSet<string> GearLists = ["robot limbs", "weapons", "clothing", "inventory", "weapon level", "armour grade"];

    /// <summary>
    /// The heading a record type falls under, by the tags both mods use.
    /// </summary>
    static string Heading(Edit e) => e.RecordType switch
    {
        "Building" or "BuildingPart" or "BuildingFunctionality" or "BuildingsSwap" => "Buildings",
        "Character" or "AnimalCharacter" or "Stats" or "Dialogue" or "DialogueLine" or "DialogAction" or "DialoguePackage" => "Characters",
        "Armour" or "MaterialSpecsClothing" => "Clothing/Armour",
        "Town" when e.Field == "distant mesh" => "Graphical",
        "Town" or "FoliageMesh" or "BiomeGroup" or "EnvironmentResources" or "MapItem" or "AmbientSound" => "Environment/Map",
        "Faction" or "FactionCampaign" or "SquadTemplate" or "WorldEventState" => "Factions",
        "Item" or "LimbReplacement" or "Weapon" or "Container" or "Crossbow" => "Items/Weapons",
        "Race" or "RaceGroup" => "Races",
        "Research" or "Artifacts" => "Research",
        _ => "Gameplay",
    };

    #endregion

    #region Unofficial Patches

    /// <summary>
    /// The included mods the Unofficial Patches take in that change looks, sound or convenience rather than fix a bug (by changelog title).
    /// </summary>
    static readonly string[] UpkQol =
    [
        "Calm Ambient Sound", "Lights Tweak", "Small resources are small", "Distant Towns", "Old Accurate Lantern Icon", "Limb Icons FIX",
        "Increased Shark No-Foliage Range", "No Hub Shrub", "Better Floor Models", "Food Storage Fix!", "Added bread to food storage",
    ];

    /// <summary>
    /// The included mods that change how the game plays rather than fix a bug (by changelog title).
    /// </summary>
    static readonly string[] UpkBalance =
    [
        "Holy Prisoner Caravan +", "Rebel Farmers+", "Shark+", "Stone Camp Traders", "Guards Give a Shit", "Swamp Leaders have diplomat status",
        "Improved Holy Nation Outlaws Faction Relations", "Shinobi Thieves coexist", "Swamper Coexistance", "Athletic Beep",
        "Gunner Recruits Can Aim", "Recruit Ray by freeing him", "Yayoi Appears", "Are We Friends Now?", "faction relations fixes",
    ];

    /// <summary>
    /// The rule for one of the Unofficial Patches' edits: its heading by record type, its description the changelog entries that name the record
    /// (newest first, at most three), its kind by the newest entry's title: looks and convenience (<see cref="UpkQol"/>, and everything under
    /// Graphical), play changes (<see cref="UpkBalance"/>), else a fix, as the compilation's own description presents its changes.
    /// </summary>
    public static Rule Upk(Edit e, IReadOnlyList<ChangelogEntry> changelog)
    {
        string heading = Heading(e);
        // Slopeless's edits are left out (LeftOut), so its entry, which names hundreds of buildings, labels nothing.
        var named = Named(changelog.Where(c => !c.Label.StartsWith("Slopeless", StringComparison.Ordinal)), e).ToList();
        string description = named.Count > 0
            ? Sentence(string.Join("; ", named.Take(3)))
            : $"Not named in the changelog: {Shown(e)}.";

        string first = named.FirstOrDefault() ?? "";
        string kind = heading == "Graphical" || UpkQol.Any(t => first.StartsWith(t, StringComparison.Ordinal)) ? Kinds.Qol
            : UpkBalance.Any(t => first.StartsWith(t, StringComparison.Ordinal)) ? Kinds.Balance
            : Kinds.Fix;
        return new Rule(kind, heading, description);
    }

    #endregion

    #region Shidan

    /// <summary>
    /// The rule for one of Shidan's edits: NPC equipment under <see cref="ShidanNpcGear"/>; else its heading by record type (Races under
    /// Characters, as Shidan's tags have no Races), described by the Unofficial Patches' changelog where it took the change from Shidan's, or by
    /// the sub-mod of Shidan's description that undoes it. Dialogue and AI changes count as fixes, the rest as balance.
    /// </summary>
    public static Rule Shidan(Edit e, IReadOnlyList<ChangelogEntry> changelog)
    {
        if (e.RecordType == "Character" && GearLists.Contains(e.List ?? ""))
        {
            return new Rule(Kinds.Balance, ShidanNpcGear,
                "NPC equipment: prosthetic robot limbs (its 'No Prosthetics on Skeletons' sub-mod undoes those on skeletons), weapons, clothing and "
                + "carried items spread over about 300 NPCs.");
        }

        string heading = Heading(e) switch { "Races" => "Characters", "Environment/Map" or "Graphical" => "Gameplay", var h => h };
        string kind = e.RecordType is "Dialogue" or "DialogueLine" or "DialogAction" or "DialoguePackage" or "AiPackage" or "AiTask"
            ? Kinds.Fix
            : Kinds.Balance;

        var named = Named(changelog.Where(c => c.Label.StartsWith("Shidan's Tweaks", StringComparison.Ordinal)), e)
            .Select(l => l.Contains(": ", StringComparison.Ordinal) ? l[(l.IndexOf(": ", StringComparison.Ordinal) + 2)..] : l)
            .ToList();
        if (named.Count > 0) return new Rule(kind, heading, Sentence(string.Join(" ", named.Take(2))) + " (as the Unofficial Patches' changelog describes it)");

        return new Rule(kind, heading, SubMod(e) ?? $"Not itemised in Shidan's description: {Shown(e)}.");
    }

    /// <summary>
    /// The sub-mod of Shidan's description that undoes this change, as its description.
    /// </summary>
    static string? SubMod(Edit e)
    {
        if (e.RecordType == "Artifacts") return "Research artifacts (its 'No Research Artifacts' sub-mod undoes them).";
        if (e.RecordType == "Faction" && e.Field == "not real") return "Fogmen and Fishmen become real factions (its 'Not Real Fogmen and Fishmen' sub-mod undoes this).";
        if (e.RecordType == "Faction" && e.List == "relations" && (e.RecordName.Contains("Tech Hunter", StringComparison.OrdinalIgnoreCase)
            || (e.TargetName ?? "").Contains("Tech Hunter", StringComparison.OrdinalIgnoreCase)))
            return "Tech Hunter alliances (its 'No Tech Hunter Alliances' sub-mod undoes them).";
        if (e.RecordType == "SquadTemplate" && e.List == "slaves") return "More slaves in slaver squads (its 'No Slave Population Increase' sub-mod undoes this).";
        return null;
    }

    #endregion

    #region Helpers

    /// <summary>
    /// The base game's dialogue records by id, each with the dialogue records listing it (a line's dialogue or earlier line, an action's line).
    /// </summary>
    static Dictionary<string, List<GameRecord>> _parents = [];

    /// <summary>
    /// Indexes the base game's dialogue tree, so a dialogue line or action is named by the dialogue holding it (the changelogs name dialogues,
    /// not their lines).
    /// </summary>
    public static void Index(GameDatabase db)
    {
        _parents = [];
        foreach (var (_, r) in db.Records)
        {
            if (r.Type is not (FcsRecordType.Dialogue or FcsRecordType.DialogueLine)) continue;

            foreach (string list in r.ReferenceLists)
            {
                foreach (var x in r.GetReferences(list))
                {
                    if (!_parents.TryGetValue(x.TargetStringId, out var p)) _parents[x.TargetStringId] = p = [];
                    if (!p.Contains(r)) p.Add(r);
                }
            }
        }
    }

    /// <summary>
    /// The names an edit's record goes by in a changelog: its own, and for a dialogue line or action the dialogues holding it.
    /// </summary>
    static IEnumerable<string> Names(Edit e)
    {
        yield return Changelog.Norm(e.RecordName);
        if (e.RecordType is not ("DialogueLine" or "DialogAction")) yield break;

        var seen = new HashSet<string> { e.Record };
        var queue = new Queue<string>([e.Record]);
        while (queue.Count > 0 && seen.Count < 200)
        {
            foreach (var parent in _parents.GetValueOrDefault(queue.Dequeue()) ?? [])
            {
                if (!seen.Add(parent.StringId)) continue;
                if (parent.Type == FcsRecordType.Dialogue) yield return Changelog.Norm(parent.Name);
                else queue.Enqueue(parent.StringId);
            }
        }
    }

    /// <summary>
    /// The labels of the entries that name the edit's record, newest first, each once.
    /// </summary>
    static IEnumerable<string> Named(IEnumerable<ChangelogEntry> changelog, Edit e)
    {
        var names = Names(e).ToHashSet(StringComparer.OrdinalIgnoreCase);
        return changelog.Where(c => c.Records.Overlaps(names)).OrderBy(c => c.Order).Select(c => c.Label).Distinct();
    }

    /// <summary>
    /// How a set's record is named in its description: a dialogue line by its dialogue.
    /// </summary>
    static string Shown(Edit e) =>
        e.RecordType is "DialogueLine" or "DialogAction" && Names(e).Skip(1).FirstOrDefault() is { } dialogue
            ? $"{Words(e.RecordType)} of dialogue '{dialogue}'"
            : $"{Words(e.RecordType)} '{e.RecordName.Trim()}'";

    /// <summary>
    /// Text ending in one full stop.
    /// </summary>
    static string Sentence(string text) => text.TrimEnd().TrimEnd('.') + ".";

    /// <summary>
    /// A record type in words: <c>DialogueLine</c> as "dialogue line".
    /// </summary>
    static string Words(string type) =>
        string.Concat(type.Select((c, i) => i > 0 && char.IsUpper(c) ? " " + char.ToLowerInvariant(c) : char.ToLowerInvariant(c).ToString()));

    #endregion
}
