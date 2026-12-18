using KenshiPatchesAndFixesMeitou.Model;
using Meitou.Data;

namespace DataGen;

/// <summary>
/// A change's kind, its source's heading and a short description of it in this mod's own words; <c>Label</c>, when set, is the last part of the
/// change set's id in place of the description's first words (Crunk's sets keep the ids they were first generated with).
/// </summary>
sealed record Rule(string Kind, string Category, string Description, string? Label = null)
{
    /// <summary>
    /// The rule for an edit left out of the data on purpose.
    /// </summary>
    public static readonly Rule LeftOut = new("", "", "");
}

/// <summary>
/// Sorts Crunk Tweak Compilation's edits under the headings of its own Workshop description (AI, Animals, Crafting/Industry, Dialogue Conditions,
/// Economy, Faction, Food, Misc, No-Go Zones, NPCs, Optimizations, Races, Recruits), with a short description in this mod's own words (no values) as the change set's description.
/// This table is the only hand-written input to the data: it decides grouping and labels, never a value.
/// </summary>
static class CrunkCategories
{
    #region Headings and lines

    /// <summary>
    /// The description's headings, in its order.
    /// </summary>
    public static readonly string[] Headings =
        ["AI", "Animals", "Crafting/Industry", "Dialogue Conditions", "Economy", "Faction", "Food", "Misc", "No-Go Zones", "NPCs", "Optimizations",
         "Races", "Recruits"];

    /// <summary>
    /// The dialogue condition DC_IS_RECRUITABLE (77): a dialogue that loses it lets anyone be recruited.
    /// </summary>
    const int IsRecruitable = 77;

    static readonly Rule Robotics = new(Kinds.Balance, "AI", "Several characters now repair robots; those without a repair kit get a wrench.", "many-characters-now-perf");
    static readonly Rule BurnHome = new(Kinds.Balance, "AI", "Burn gets an AI package to stay home and repair robots.", "burn-given-an-ai-package");
    static readonly Rule Thieves = new(Kinds.Fix, "AI", "Shinobi Thieves towers get their own AI, so the thieves stay at their tower when an allied player is caught stealing.", "shinobi-thieves-towers-h");
    static readonly Rule Hospital = new(Kinds.Fix, "AI", "Hospital AI fixed; hospital beds can be rented.", "hospital-ai-no-longer-go");
    static readonly Rule RaidFood = new(Kinds.Fix, "AI", "Food raids no longer loot before they have beaten the player.", "raids-which-steal-food-d");
    static readonly Rule Cannibals = new(Kinds.Balance, "AI", "Cannibals cage their captives first and fight less while carrying bodies.", "cannibals-prioritise-pla");
    static readonly Rule Leaders = new(Kinds.Balance, "AI", "Faction leaders guard their squads; guards wander off less.", "faction-leaders-protect-");
    static readonly Rule Scraphouse = new(Kinds.Balance, "AI", "The Scraphouse shop squad gets its own AI package.", "the-scraphouse-shop-squa");
    static readonly Rule Portraits = new(Kinds.Fix, "Animals", "Animal portraits realigned.", "fixed-misaligned-portrai");
    static readonly Rule Hunger = new(Kinds.Balance, "Animals", "Animal hunger rates changed.", "adjusted-hunger-rates-fo");
    static readonly Rule Spiders = new(Kinds.Balance, "Animals", "Blood Spiders swim slower and avoid water more.", "blood-spiders-swim-50-sl");
    static readonly Rule Bull = new(Kinds.Balance, "Animals", "Domesticated bulls get more head health.", "domesticated-bull-head-h");
    static readonly Rule Crabs = new(Kinds.Balance, "Animals", "Crabs can spawn as female.", "crabs-have-a-50-chance-t");
    static readonly Rule Pup = new(Kinds.Qol, "Animals", "Settler's Pup becomes a puppy.", "settler-s-pup-is-now-a-p");
    static readonly Rule DogsIndoors = new(Kinds.Fix, "Animals", "Bonedogs and Boneyard Wolves can go indoors.", "bonedogs-and-boneyard-wo");
    static readonly Rule ChainBench = new(Kinds.Balance, "Crafting/Industry", "The chain armour bench works faster.", "chain-armour-crafting-be");
    static readonly Rule Crafts = new(Kinds.Qol, "Crafting/Industry", "Some items move to other crafting benches.", "lanterns-at-the-clothing");
    static readonly Rule Tools = new(Kinds.Balance, "Crafting/Industry", "Grind Machine and Wrench get new uses; tool recipes changed.", "grind-machine-works-like");
    static readonly Rule SmithScale = new(Kinds.Qol, "Crafting/Industry", "Weapon and heavy armour smithies made smaller.", "weapon-smith-i-ii-iii-an");
    static readonly Rule StorageSize = new(Kinds.Qol, "Crafting/Industry", "Weapon cabinet, weapon stand and item furnace storage enlarged.", "weapon-cabinet-weapon-st");
    static readonly Rule RoboticsStorage = new(Kinds.Qol, "Crafting/Industry", "Robotics storage limits changed.", "robotics-storage-limits-");
    static readonly Rule Recruitable = new(Kinds.Balance, "Dialogue Conditions", "Recruit dialogues no longer require the recruitable condition.", "removed-the-dc-is-recrui");
    static readonly Rule AntiSlavers = new(Kinds.Fix, "Dialogue Conditions", "Two dialogues that made Anti-Slavers join at random removed.", "removed-2-dialogues-that");
    static readonly Rule EatingSounds = new(Kinds.Fix, "Dialogue Conditions", "Fogmen and Gurgler eating sounds repeat less.", "repetition-limit-on-fogm");
    static readonly Rule DialogueFixes = new(Kinds.Fix, "Dialogue Conditions", "Dialogue condition fixes (slave trading, hive traders, intruders, slave hunters, Sand Ninjas).", "dialogue-condition-fixes");
    static readonly Rule Vendors = new(Kinds.Balance, "Economy", "Shop stock changed at several kinds of shop.", "shop-stock-lanterns-at-t");
    static readonly Rule Relations = new(Kinds.Balance, "Faction", "Faction relations changed between several factions.", "faction-relations-mongre");
    static readonly Rule FlotsamAllies = new(Kinds.Balance, "Faction", "Flotsam Ninjas reinforce their Shek allies.", "flotsam-ninjas-reinforce");
    static readonly Rule CannibalFood = new(Kinds.Fix, "Food", "Cannibals can eat raw meat.", "cannibals-can-eat-raw-me");
    static readonly Rule Feeder = new(Kinds.Qol, "Food", "Animal Feeder takes only raw meat, is larger and is hauled to and from automatically.", "animal-feeder-holds-only");
    static readonly Rule Rations = new(Kinds.Balance, "Food", "Ration packs made craftable.", "ration-packs-craftable-w");
    static readonly Rule Lockpick = new(Kinds.Fix, "Misc", "Lockpicking always keeps some chance of success, avoiding soft-locks.", "minimum-lockpicking-chan");
    static readonly Rule Tents = new(Kinds.Fix, "Misc", "Market tents get collision and can be dismantled.", "market-tents-get-collisi");
    static readonly Rule Respawn = new(Kinds.Balance, "Misc", "Shops, bars and Holy Farm squads respawn.", "all-shops-and-bars-respa");
    static readonly Rule Thrones = new(Kinds.Balance, "Misc", "Imprisonment and throne research changed.", "imprisonment-at-tech-lev");
    static readonly Rule KingInventory = new(Kinds.Qol, "Misc", "Southern Hive King's inventory enlarged.", "southern-hive-king-s-inv");
    static readonly Rule Honorable = new(Kinds.Fix, "Misc", "Honorable personality fixed.", "fixed-the-bug-that-kept-");
    static readonly Rule Scrawny = new(Kinds.Fix, "Misc", "Scrawny Cannibals' body proportions fixed.", "removed-the-bod-file-fro");
    static readonly Rule Misc = new(Kinds.Fix, "Misc", "Small fixes not named in the description.", "small-fixes-not-named-in");
    static readonly Rule NoGo = new(Kinds.Balance, "No-Go Zones", "Faction no-go zones changed.", "faction-no-go-zones-chan");
    static readonly Rule CloudNinjas = new(Kinds.Qol, "NPCs", "Cloud Ninjas wear a different mask.", "cloud-ninjas-wear-mask-t");
    static readonly Rule HolyFlame = new(Kinds.Qol, "NPCs", "More Holy Nation NPCs carry the Holy Flame.", "many-holy-nation-npcs-ca");
    static readonly Rule Surgeon = new(Kinds.Qol, "NPCs", "The Hub gets a plastic surgeon.", "the-hub-has-a-plastic-su");
    static readonly Rule DistantMeshes = new(Kinds.Qol, "Optimizations", "Distant meshes turned off for some towns and camps.", "distant-meshes-off-for-s");
    static readonly Rule Blood = new(Kinds.Qol, "Races", "Hive races, Skimmers and Skin Spiders bleed like insects.", "hivers-deadhivers-southe");
    static readonly Rule AcidImmune = new(Kinds.Balance, "Races", "Deadhivers are immune to acid.", "deadhive-immune-to-acid");
    static readonly Rule Beards = new(Kinds.Fix, "Races", "Scorchlanders get their missing beards.", "added-missing-beards-for");
    static readonly Rule Recruits = new(Kinds.Balance, "Recruits", "Several recruits' stats and backgrounds changed.", "recruit-tweaks-red-is-ma");

    #endregion

    #region Rules

    /// <summary>
    /// The characters given robotics (and a wrench).
    /// </summary>
    static readonly HashSet<string> RoboticsCharacters =
    [
        "1833-gamedata.base", "55816-Dialogue.mod", "55817-Dialogue.mod", "55818-Dialogue.mod", "59030-Dialogue.mod", "50250-rebirth.mod",
        "96407-rebirth.mod", "96409-rebirth.mod", "1533509-rebirth.mod", "1533511-rebirth.mod", "1533664-rebirth.mod", "1533668-rebirth.mod",
        "1533858-rebirth.mod", "1533876-rebirth.mod", "62855-rebirth.mod",
    ];

    /// <summary>
    /// The rule for one edit; <paramref name="recordEdits"/> are all of the source's edits of the same record.
    /// </summary>
    public static Rule Of(Edit e, IReadOnlyList<Edit> recordEdits, GameDatabase db) => e.RecordType switch
    {
        "Constants" => Lockpick,
        "AiPackage" or "AiTask" => Ai(e),
        "FactionCampaign" => e.Record == "99187-Dialogue.mod" ? FlotsamAllies : RaidFood,
        "Character" => Character(e),
        "AnimalCharacter" => e.Field == "female chance" ? Crabs : KingInventory,
        "Armour" => Misc,
        "BuildingPart" => Tents,
        "Building" => Building(e),
        "BuildingFunctionality" => e.List == "animation" ? Misc : Crafts,
        "Item" => e.RecordName is "Lantern" or "Hacksaw" ? Crafts : Tools,
        "Personality" => Honorable,
        "Research" => e.RecordName == "Advanced Cooking" ? Rations : Thrones,
        "Stats" => Recruits,
        "Race" => Race(e),
        "Faction" => e.List == "no-go zones" ? NoGo : Relations,
        "Town" => e.List == "bar squads" ? Surgeon : DistantMeshes,
        "VendorList" => Vendors,
        "SquadTemplate" => Squad(e),
        "Dialogue" or "DialogueLine" or "DialogAction" or "DialoguePackage" => Dialogue(e, recordEdits, db),
        _ => throw new InvalidOperationException($"no Crunk rule for {e.RecordType} {e.Record}"),
    };

    /// <summary>
    /// AI packages and tasks, by package.
    /// </summary>
    static Rule Ai(Edit e) => e.RecordName switch
    {
        "Burn" or "Robotics" or "Robotics non-urgent" or "Sit Around" => e.RecordName == "Burn" ? BurnHome : Robotics,
        "Retreat and loot food" or "Retreat and DONT loot food" or "Assault Town and loot food" => RaidFood,
        "CAI Thieves Stay Home" => Thieves,
        "Shop-Scraphouse" => Scraphouse,
        "Hospital" => Hospital,
        "Cannibal patrol map (short range)" or "Cannibal Raid Retreat" => Cannibals,
        _ => Leaders,
    };

    /// <summary>
    /// Characters: robotics and wrenches, the Holy Flame, recruits, and single fixes.
    /// </summary>
    static Rule Character(Edit e)
    {
        if (RoboticsCharacters.Contains(e.Record)) return Robotics;
        if (e.RecordName == "Scrawny Cannibal") return Scrawny;
        if (e.RecordName == "Cloud Ninja") return CloudNinjas;
        if (e.RecordName == "Infinite Wingwang") return Surgeon;
        return e.List == "inventory" ? HolyFlame : Recruits;
    }

    /// <summary>
    /// Buildings: crafting benches and storage, the feeder, thrones and the prisoner pole.
    /// </summary>
    static Rule Building(Edit e)
    {
        if (e.RecordName == "Animal Feeder") return Feeder;
        if (e.RecordName == "Storage: Robotics") return RoboticsStorage;
        if (e.Field == "output rate") return ChainBench;
        if (e.Field == "scale") return SmithScale;
        return e.List == "construction" ? Thrones : StorageSize;
    }

    /// <summary>
    /// Races: by field (portraits, hunger, water, blood, weather immunity, food, beards).
    /// </summary>
    static Rule Race(Edit e)
    {
        string field = e.Field ?? e.List ?? "";
        if (field.StartsWith("portrait", StringComparison.Ordinal)) return Portraits;
        if (field is "swim speed mult" or "water avoidance") return Spiders;
        if (field == "hunger rate") return Hunger;
        if (field == "pathfind footprint radius") return DogsIndoors;
        if (field == "combat anatomy") return Bull;
        if (field == "blood colour") return Blood;
        if (field == "single gender") return Crabs;
        if (field.StartsWith("weather immunity", StringComparison.Ordinal)) return AcidImmune;
        if (field == "special food") return e.RecordName.StartsWith("Cannibal", StringComparison.Ordinal) ? CannibalFood : AcidImmune;
        return Beards;
    }

    /// <summary>
    /// Squad templates: respawning shops, vendors, AI packages, beds, and recruits.
    /// </summary>
    static Rule Squad(Edit e)
    {
        if (e.Field == "regenerates") return Respawn;
        if (e.Field == "public beds") return Hospital;
        if (e.RecordName == "teds tower") return BurnHome;
        if (e.Field == "buys illegal" || e.List == "AI packages") return e.RecordName == "Scraphouse" ? Scraphouse : Thieves;
        if (e.List == "vendors") return Vendors;
        return e.List == "animals2" ? Pup : Recruits;
    }

    /// <summary>
    /// Dialogue records: recruit conditions removed, the anti-slaver dialogues, eating sounds, the Hub's surgeon, the rest of the condition fixes.
    /// </summary>
    static Rule Dialogue(Edit e, IReadOnlyList<Edit> recordEdits, GameDatabase db)
    {
        if (e.RecordName == "Wingwang") return Surgeon;
        if (e.RecordName is "eating sounds" || recordEdits.Any(x => x.Field == "repetition limit")) return EatingSounds;
        if (e.RecordType == "DialoguePackage" || e.RecordName.StartsWith("Anti slaver", StringComparison.Ordinal)) return AntiSlavers;
        return recordEdits.Any(x => RemovesRecruitable(x, db)) ? Recruitable : DialogueFixes;
    }

    /// <summary>
    /// Whether an edit takes a DC_IS_RECRUITABLE condition out of a dialogue's conditions.
    /// </summary>
    static bool RemovesRecruitable(Edit e, GameDatabase db) =>
        e.Op == EditOps.Reference && e.List == "conditions" && e.New.State == States.Removed
        && db.Find(e.Target!)?.GetInt("condition name", -1) == IsRecruitable;

    #endregion
}
