using System.Reflection;
using KenshiPatchesAndFixesMeitou.Model;
using KenshiPatchesAndFixesMeitou.Rules;
using KenshiPatchesAndFixesMeitou.Troubleshoot;
using Meitou.Modding;

namespace KenshiPatchesAndFixesMeitou.Settings;

/// <summary>
/// The Mods page toggles: one per source mod, one per kind of change, one per heading of each source. A change set is applied only while its
/// source, its kind and its heading are all on. Read once at game start (the data phase), so a change takes effect at the next start. The page:
/// on top the preset that sets them all (<see cref="Presets"/>), a line saying what is in force, the original-mods warning and the switch listing
/// every toggle; then one sub-group per source, its header row the source's toggle with its headings under it (listed under Custom or with that
/// switch on, as the kinds are); at the bottom Shidan's NPC gear and the troubleshooting helper (<see cref="Bisect"/>), folded behind its own
/// switch. The property names are the keys <c>meitou.user.json</c> keeps, so moving or relabelling a row keeps the saved values.
/// </summary>
public sealed class PatchSettings
{
    #region Text

    /// <summary>
    /// The line the preset's hint ends with (the notices say it again on each change).
    /// </summary>
    const string Restart = " Takes effect at the next game start.";

    /// <summary>
    /// The sub-groups: each source's, whose header row is the source's own toggle with its headings under it.
    /// </summary>
    const string UpkGroup = "Unofficial Patches for Kenshi";

    const string ShidanGroup = "Shidan's Tweaks & Fixes";

    const string CrunkGroup = "Crunk Tweak Compilation";

    const string MeitouGroup = "This mod's own fixes";

    const string RuleGroup = "Race rules";

    /// <summary>
    /// The sub-group of the small mods merged whole: the four of 0.1.0 (Fixed Farm Storage, Storage Amount Doubled, Cubic Cubes, Training Dummy
    /// (Attack Stat) Tweak: each a source toggle with its one heading under it) and the 29 of 0.2.0 (one source toggle each; their one heading
    /// has no toggle). One group since 0.2.2 (it was "Small mods taken in whole" and "Small mods"; only the labels moved, the keys are the
    /// property names, so saved values still load). Listed as the headings are (under Custom, or with Show all toggles on), so the page stays
    /// short under a preset; each one's source toggle follows the presets by its kind (<see cref="SmallModKinds"/>, <see cref="Presets"/>).
    /// </summary>
    const string SmallModsGroup = "Small mods";

    /// <summary>
    /// The sub-group of this mod's own longer mercenary contracts: its header row, listed always, like the sources' rows.
    /// </summary>
    const string ContractsGroup = "Longer mercenary contracts";

    /// <summary>
    /// The sub-group of the lamp fix: its header row, listed always, like the sources' rows.
    /// </summary>
    const string LampGroup = "Walls block lamp light";

    /// <summary>
    /// The sub-group of the kind toggles.
    /// </summary>
    const string KindGroup = "Kinds of change";

    /// <summary>
    /// The sub-group of Shidan's NPC gear toggle, its header row, at the bottom.
    /// </summary>
    const string GearGroup = "Shidan's NPC gear";

    /// <summary>
    /// The sub-group of the troubleshooting helper and the status rows, at the bottom.
    /// </summary>
    const string TroubleGroup = "Troubleshooting";

    #endregion

    #region Top

    /// <summary>
    /// The preset the toggles follow (<see cref="Presets"/>): choosing one sets every toggle; changing a toggle by hand makes it Custom.
    /// </summary>
    [Setting("Preset", Options = [Presets.FixesOnly, Presets.Balanced, Presets.Everything, Presets.Custom],
        Hint = "Sets every toggle. Fixes only: bug fixes. Balanced: fixes and quality of life. Everything: all. Custom: your own toggles (a "
            + "hand change makes it Custom)." + Restart)]
    public string Preset { get; set; } = Presets.Everything;

    /// <summary>
    /// What the toggles turn on, in one line; read-only.
    /// </summary>
    [Setting("In force", Hint = "What the toggles turn on (read-only).")]
    public string InForce
    {
        get => Summary();
        set { }
    }

    /// <summary>
    /// The original source mods found loaded; read-only, shown only then.
    /// </summary>
    [Setting("Warning", Hint = "Original source mods enabled alongside this one (read-only).", VisibleWhen = nameof(WarningShown), MaxLength = 1024)]
    public string Warning
    {
        get => Ui.OriginalMods.Notice(Ui.OriginalMods.Warned(Shown.Loaded, this));
        set { }
    }

    /// <summary>
    /// Shows the kind and heading toggles under a preset (under Custom they are always shown).
    /// </summary>
    [Setting("Show all toggles", Hint = "Lists the kind and heading toggles, which the preset sets. Always listed under Custom.")]
    public bool ShowAllToggles { get; set; }

    #endregion

    #region Unofficial Patches

    /// <summary>
    /// Whether Unofficial Patches for Kenshi's changes apply.
    /// </summary>
    [Setting("Unofficial Patches for Kenshi", Hint = "Its record fixes (not its Slopeless part, files or level data).", SubGroup = UpkGroup,
        Header = true)]
    public bool Upk { get; set; } = true;

    /// <summary>
    /// Unofficial Patches: Buildings.
    /// </summary>
    [Setting("Buildings", Hint = "Power values, ovens, furnaces, lights, the hive dome ring.", SubGroup = UpkGroup, VisibleWhen = nameof(UpkShown))]
    public bool UpkBuildings { get; set; } = true;

    /// <summary>
    /// Unofficial Patches: Characters.
    /// </summary>
    [Setting("Characters", Hint = "Dialogue conditions, healing for gangs and bosses, recruits.", SubGroup = UpkGroup, VisibleWhen = nameof(UpkShown))]
    public bool UpkCharacters { get; set; } = true;

    /// <summary>
    /// Unofficial Patches: Clothing/Armour.
    /// </summary>
    [Setting("Clothing/Armour", Hint = "Fog Masks, Tin Can, chain shirt, ninja mask.", SubGroup = UpkGroup, VisibleWhen = nameof(UpkShown))]
    public bool UpkClothing { get; set; } = true;

    /// <summary>
    /// Unofficial Patches: Environment/Map.
    /// </summary>
    [Setting("Environment/Map", Hint = "Towns, ambient sounds, small resource rocks, swamp villages.", SubGroup = UpkGroup,
        VisibleWhen = nameof(UpkShown))]
    public bool UpkEnvironment { get; set; } = true;

    /// <summary>
    /// Unofficial Patches: Factions.
    /// </summary>
    [Setting("Factions", Hint = "Relations, squads, raids, campaigns, caravans.", SubGroup = UpkGroup, VisibleWhen = nameof(UpkShown))]
    public bool UpkFactions { get; set; } = true;

    /// <summary>
    /// Unofficial Patches: Gameplay.
    /// </summary>
    [Setting("Gameplay", Hint = "AI packages and tasks, vendor lists.", SubGroup = UpkGroup, VisibleWhen = nameof(UpkShown))]
    public bool UpkGameplay { get; set; } = true;

    /// <summary>
    /// Unofficial Patches: Graphical.
    /// </summary>
    [Setting("Graphical", Hint = "Distant town meshes.", SubGroup = UpkGroup, VisibleWhen = nameof(UpkShown))]
    public bool UpkGraphical { get; set; } = true;

    /// <summary>
    /// Unofficial Patches: Items/Weapons.
    /// </summary>
    [Setting("Items/Weapons", Hint = "Item names and data.", SubGroup = UpkGroup, VisibleWhen = nameof(UpkShown))]
    public bool UpkItems { get; set; } = true;

    /// <summary>
    /// Unofficial Patches: Races.
    /// </summary>
    [Setting("Races", Hint = "Hiver foods, animal weapons.", SubGroup = UpkGroup, VisibleWhen = nameof(UpkShown))]
    public bool UpkRaces { get; set; } = true;

    /// <summary>
    /// Unofficial Patches: Research.
    /// </summary>
    [Setting("Research", Hint = "Ore Drill, Mounted Crossbow, composite runners.", SubGroup = UpkGroup, VisibleWhen = nameof(UpkShown))]
    public bool UpkResearch { get; set; } = true;

    #endregion

    #region Shidan

    /// <summary>
    /// Whether Shidan's Tweaks &amp; Fixes' changes apply.
    /// </summary>
    [Setting("Shidan's Tweaks & Fixes", Hint = "Its tweaks and fixes (not its coloured clothes; its NPC gear toggle is at the bottom).",
        SubGroup = ShidanGroup, Header = true)]
    public bool Shidan { get; set; } = true;

    /// <summary>
    /// Shidan: Buildings.
    /// </summary>
    [Setting("Buildings", Hint = "Armour on crafting benches.", SubGroup = ShidanGroup, VisibleWhen = nameof(ShidanShown))]
    public bool ShidanBuildings { get; set; } = true;

    /// <summary>
    /// Shidan: Characters.
    /// </summary>
    [Setting("Characters", Hint = "Names, race parameters, hiver foods, bounty dialogue.", SubGroup = ShidanGroup, VisibleWhen = nameof(ShidanShown))]
    public bool ShidanCharacters { get; set; } = true;

    /// <summary>
    /// Shidan: Factions.
    /// </summary>
    [Setting("Factions", Hint = "Tech Hunter alliances, more slaves, Fogmen and Fishmen factions.", SubGroup = ShidanGroup,
        VisibleWhen = nameof(ShidanShown))]
    public bool ShidanFactions { get; set; } = true;

    /// <summary>
    /// Shidan: Gameplay.
    /// </summary>
    [Setting("Gameplay", Hint = "AI packages, towns, world data.", SubGroup = ShidanGroup, VisibleWhen = nameof(ShidanShown))]
    public bool ShidanGameplay { get; set; } = true;

    /// <summary>
    /// Shidan: Items/Weapons.
    /// </summary>
    [Setting("Items/Weapons", Hint = "The Gurgler Head's icon.", SubGroup = ShidanGroup, VisibleWhen = nameof(ShidanShown))]
    public bool ShidanItems { get; set; } = true;

    #endregion

    #region Crunk

    /// <summary>
    /// Whether Crunk Tweak Compilation's changes apply.
    /// </summary>
    [Setting("Crunk Tweak Compilation", Hint = "Its tweaks and fixes.", SubGroup = CrunkGroup, Header = true)]
    public bool Crunk { get; set; } = true;

    /// <summary>
    /// Crunk: AI.
    /// </summary>
    [Setting("AI", Hint = "Robotics jobs, food raids, hospitals, cannibals, thieves, leaders.", SubGroup = CrunkGroup, VisibleWhen = nameof(CrunkShown))]
    public bool CrunkAi { get; set; } = true;

    /// <summary>
    /// Crunk: Animals.
    /// </summary>
    [Setting("Animals", Hint = "Portraits, hunger, spiders in water, crabs, dogs indoors.", SubGroup = CrunkGroup, VisibleWhen = nameof(CrunkShown))]
    public bool CrunkAnimals { get; set; } = true;

    /// <summary>
    /// Crunk: Crafting/Industry.
    /// </summary>
    [Setting("Crafting/Industry", Hint = "Bench recipes and speeds, wrench and grind machine, storage sizes.", SubGroup = CrunkGroup,
        VisibleWhen = nameof(CrunkShown))]
    public bool CrunkCrafting { get; set; } = true;

    /// <summary>
    /// Crunk: Dialogue Conditions.
    /// </summary>
    [Setting("Dialogue Conditions", Hint = "Recruiting regardless of stats, slave buying, slaver and slave hunter fixes.", SubGroup = CrunkGroup,
        VisibleWhen = nameof(CrunkShown))]
    public bool CrunkDialogue { get; set; } = true;

    /// <summary>
    /// Crunk: Economy.
    /// </summary>
    [Setting("Economy", Hint = "More shop stock: lanterns, kits, backpacks, blueprints.", SubGroup = CrunkGroup, VisibleWhen = nameof(CrunkShown))]
    public bool CrunkEconomy { get; set; } = true;

    /// <summary>
    /// Crunk: Faction.
    /// </summary>
    [Setting("Faction", Hint = "Relations, Flotsam Ninja reinforcements.", SubGroup = CrunkGroup, VisibleWhen = nameof(CrunkShown))]
    public bool CrunkFaction { get; set; } = true;

    /// <summary>
    /// Crunk: Food.
    /// </summary>
    [Setting("Food", Hint = "Cannibals eat raw meat, the Animal Feeder, ration packs.", SubGroup = CrunkGroup, VisibleWhen = nameof(CrunkShown))]
    public bool CrunkFood { get; set; } = true;

    /// <summary>
    /// Crunk: Misc.
    /// </summary>
    [Setting("Misc", Hint = "Shops and bars respawn, lockpicking soft-lock, thrones, small fixes.", SubGroup = CrunkGroup,
        VisibleWhen = nameof(CrunkShown))]
    public bool CrunkMisc { get; set; } = true;

    /// <summary>
    /// Crunk: No-Go Zones.
    /// </summary>
    [Setting("No-Go Zones", Hint = "Where faction squads may travel.", SubGroup = CrunkGroup, VisibleWhen = nameof(CrunkShown))]
    public bool CrunkNoGo { get; set; } = true;

    /// <summary>
    /// Crunk: NPCs.
    /// </summary>
    [Setting("NPCs", Hint = "Holy Flame, Cloud Ninja masks, a plastic surgeon in the Hub.", SubGroup = CrunkGroup, VisibleWhen = nameof(CrunkShown))]
    public bool CrunkNpcs { get; set; } = true;

    /// <summary>
    /// Crunk: Optimizations.
    /// </summary>
    [Setting("Optimizations", Hint = "No distant meshes for swamp and Burning Forest towns and camps.", SubGroup = CrunkGroup,
        VisibleWhen = nameof(CrunkShown))]
    public bool CrunkOptimizations { get; set; } = true;

    /// <summary>
    /// Crunk: Races.
    /// </summary>
    [Setting("Races", Hint = "Hive blood, Deadhive acid immunity, Scorchlander beards.", SubGroup = CrunkGroup, VisibleWhen = nameof(CrunkShown))]
    public bool CrunkRaces { get; set; } = true;

    /// <summary>
    /// Crunk: Recruits.
    /// </summary>
    [Setting("Recruits", Hint = "Stats and traits of six recruits.", SubGroup = CrunkGroup, VisibleWhen = nameof(CrunkShown))]
    public bool CrunkRecruits { get; set; } = true;

    #endregion

    #region This mod's own

    /// <summary>
    /// Whether this mod's own change sets apply (data/meitou.json).
    /// </summary>
    [Setting("This mod's own fixes", Hint = "What the sources left unfinished, and text fixes.", SubGroup = MeitouGroup,
        Header = true)]
    public bool Meitou { get; set; } = true;

    /// <summary>
    /// This mod's own fixes: AI.
    /// </summary>
    [Setting("AI", Hint = "Guards Give a Shit's rescue addon (left out while GuardsGiveAShit.mod is loaded).", SubGroup = MeitouGroup,
        VisibleWhen = nameof(MeitouShown))]
    public bool MeitouAi { get; set; } = true;

    /// <summary>
    /// This mod's own fixes: Text.
    /// </summary>
    [Setting("Text", Hint = "KLR arm descriptions, King Gurgler Head, a drone's typo.", SubGroup = MeitouGroup, VisibleWhen = nameof(MeitouShown))]
    public bool MeitouText { get; set; } = true;

    #endregion

    #region Race rules

    /// <summary>
    /// Whether the race rules apply.
    /// </summary>
    [Setting("Race rules", Hint = "Hive dialogue filters worked out on the loaded data. Off: the sources' own edits of them are not made either.",
        SubGroup = RuleGroup, Header = true)]
    public bool RaceRules { get; set; } = true;

    /// <summary>
    /// The South Hive Prince says western Hive Prince lines.
    /// </summary>
    [Setting("South Hive Prince speaks", Hint = "Says Hive Prince lines.", SubGroup = RuleGroup, VisibleWhen = nameof(RulesShown))]
    public bool RuleSouthHivePrinceMyRace { get; set; } = true;

    /// <summary>
    /// Lines said to a Hive Prince reach the South Hive Prince.
    /// </summary>
    [Setting("Lines to the South Hive Prince", Hint = "Hears lines said to a Hive Prince.", SubGroup = RuleGroup, VisibleWhen = nameof(RulesShown))]
    public bool RuleSouthHivePrinceTargetRace { get; set; } = true;

    /// <summary>
    /// The Deadhive Prince says western Hive Prince lines.
    /// </summary>
    [Setting("Deadhive Prince speaks", Hint = "Says Hive Prince lines.", SubGroup = RuleGroup, VisibleWhen = nameof(RulesShown))]
    public bool RuleDeadhivePrinceMyRace { get; set; } = true;

    /// <summary>
    /// Lines said to a Hive Prince reach the Deadhive Prince.
    /// </summary>
    [Setting("Lines to the Deadhive Prince", Hint = "Hears lines said to a Hive Prince.", SubGroup = RuleGroup, VisibleWhen = nameof(RulesShown))]
    public bool RuleDeadhivePrinceTargetRace { get; set; } = true;

    /// <summary>
    /// Lines said to a Hive Prince reach the Hive Queen.
    /// </summary>
    [Setting("Lines to the Hive Queen", Hint = "Hears lines said to a Hive Prince.", SubGroup = RuleGroup, VisibleWhen = nameof(RulesShown))]
    public bool RuleHiveQueenTargetRace { get; set; } = true;

    /// <summary>
    /// The South Hive drones say and hear western drone lines.
    /// </summary>
    [Setting("South Hive drones", Hint = "Say and hear western drone lines.", SubGroup = RuleGroup, VisibleWhen = nameof(RulesShown))]
    public bool RuleSouthHiveDrones { get; set; } = true;

    #endregion

    #region Small mods

    // 0.2.2: the 0.1.0 group "Small mods taken in whole" and the 0.2.0 group "Small mods" merged into this one group: fixes first, then quality
    // of life, then balance (SmallModKinds), each alphabetical by label; a 0.1.0 mod's heading row stays under its source row. Keys, types and
    // defaults unchanged, so saved settings load as before.

    /// <summary>
    /// #37 Accurate zones (after Workshop 3379831802, src/Zones, 0.3.0): the game's zone map carried on to the coast (fix).
    /// </summary>
    [Setting("Accurate zones", Hint = "Zones reach the real coast, so weather and spawns fit there. Idea: Schizophrenic Cat-Lon.", SubGroup = SmallModsGroup, VisibleWhen = nameof(Detail))]
    public bool CoastZones { get; set; } = true;

    /// <summary>
    /// Whether Fixed Farm Storage's changes apply.
    /// </summary>
    [Setting("Fixed Farm Storage", Hint = "Swifvente's mod, merged.", SubGroup = SmallModsGroup, VisibleWhen = nameof(Detail))]
    public bool FarmStorage { get; set; } = true;

    /// <summary>
    /// Fixed Farm Storage: Farm storage sizes.
    /// </summary>
    [Setting("Farm storage sizes", Hint = "Farms store what the largest farm yields (wheat 100, hemp 64...).", SubGroup = SmallModsGroup,
        VisibleWhen = nameof(FarmStorageShown))]
    public bool FarmStorageSizes { get; set; } = true;

    /// <summary>
    /// #33 Noble Hunters wear sandals (Workshop 3240003628, data/nobleshoes.json, 0.3.0) (fix).
    /// </summary>
    [Setting("Noble Hunters wear sandals", Hint = "Noble Hunters wear wooden sandals instead of going barefoot. By Souls.", SubGroup = SmallModsGroup, VisibleWhen = nameof(Detail))]
    public bool NobleHunterShoes { get; set; } = true;

    /// <summary>
    /// #28 NPCs actually use their Splint Kits (Workshop 2914423253, data/splints.json): its changes, merged whole (fix).
    /// </summary>
    [Setting("NPCs actually use their Splint Kits", Hint = "NPCs splint wounds in 6 more AI packages (the rest come with the Unofficial Patches). By FrankieWuzHere.", SubGroup = SmallModsGroup, VisibleWhen = nameof(Detail))]
    public bool SplintKits { get; set; } = true;

    /// <summary>
    /// #38 White gorillo fur (after Workshop 3348770158, data/gorillofur.json, 0.3.0) (fix).
    /// </summary>
    [Setting("White gorillo fur", Hint = "White gorillos' fur strands are white like the rest of them. Idea: FieryPhoenix.", SubGroup = SmallModsGroup, VisibleWhen = nameof(Detail))]
    public bool GorilloFur { get; set; } = true;

    /// <summary>
    /// #25 Let's Talk (Workshop 1575316590, data/letstalk.json): its changes, merged whole (quality of life).
    /// </summary>
    [Setting("Let's Talk", Hint = "NPCs repeat their lines less often. By BLKCandy.", SubGroup = SmallModsGroup, VisibleWhen = nameof(Detail))]
    public bool LetsTalk { get; set; } = true;

    /// <summary>
    /// #30 Vanilla Armor Colors (Workshop 3124062540, data/armorcolors.json): its changes, merged whole (quality of life).
    /// </summary>
    [Setting("Vanilla Armor Colors", Hint = "25 armours take dye colours instead of ignoring them. By SCARaw.", SubGroup = SmallModsGroup, VisibleWhen = nameof(Detail))]
    public bool VanillaArmorColors { get; set; } = true;

    /// <summary>
    /// #16 2x Gate Strength (Workshop 1709397606, data/strongergates.json): its changes, merged whole (balance).
    /// </summary>
    [Setting("2x Gate Strength", Hint = "Defensive gates cost more materials and are twice as strong. By Copper.", SubGroup = SmallModsGroup, VisibleWhen = nameof(Detail))]
    public bool StrongerGates { get; set; } = true;

    /// <summary>
    /// #36 Backpack Distribution (Workshop 1587201079, data/backpacks.json, 0.3.0) (balance).
    /// </summary>
    [Setting("Backpack Distribution", Hint = "Caravans, mercenaries, drifters and travellers wear backpacks. By BLKCandy.", SubGroup = SmallModsGroup, VisibleWhen = nameof(Detail))]
    public bool BackpackDistribution { get; set; } = true;

    /// <summary>
    /// #21 Bigger mine storage (data/hardlabor.json, balance): the base game's three hand mining jobs (Ore mine, Stone mine, copper mine) hold 50
    /// instead of 5 / 10, the storage of Hard labor uses strength (Workshop 1450242948, by lucidmadness). 0.2.3: that mod's Strength jobs are no
    /// longer carried, so hand mining uses Labouring again; only its storage is. The key stays HardLaborStrength and the source "hardlabor" on
    /// purpose: settings files saved by 0.2.2 and earlier keep their value (a player who had the old row off keeps the storage off, one who had it
    /// on keeps it), and the presets, Custom and a troubleshooting run saved then read the same key.
    /// </summary>
    [Setting("Bigger mine storage", Hint = "Hand mines hold 50 instead of 5-10 (drills on the same jobs too). From Hard labor uses strength, by lucidmadness.", SubGroup = SmallModsGroup, VisibleWhen = nameof(Detail))]
    public bool HardLaborStrength { get; set; } = true;

    /// <summary>
    /// #6 Complex AI - Anti-Assassinate (Workshop 3467763726, data/antiassassinate.json): its changes, merged whole (balance since 0.2.2, SmallModKinds; its data says fix).
    /// </summary>
    [Setting("Complex AI - Anti-Assassinate", Hint = "NPCs react to assassination attempts on them. By crunk aint dead.", SubGroup = SmallModsGroup, VisibleWhen = nameof(Detail))]
    public bool AntiAssassinate { get; set; } = true;

    /// <summary>
    /// #5 Complex AI - Anti-Sneak (Workshop 3466377079, data/antisneak.json): its changes, merged whole (balance).
    /// </summary>
    [Setting("Complex AI - Anti-Sneak", Hint = "Shopkeepers and squads react to sneaking in their shops and camps. By crunk aint dead.", SubGroup = SmallModsGroup, VisibleWhen = nameof(Detail))]
    public bool AntiSneak { get; set; } = true;

    /// <summary>
    /// #11 Copper prices 50% lower (Workshop 3387620331, data/cheapcopper.json): its changes, merged whole (balance).
    /// </summary>
    [Setting("Copper prices 50% lower", Hint = "Copper ore is worth half as much. By MandalfTheGreen.", SubGroup = SmallModsGroup, VisibleWhen = nameof(Detail))]
    public bool CheaperCopper { get; set; } = true;

    /// <summary>
    /// #20 Crossbows are now FUN (Workshop 1354878627, data/funcrossbows.json): its changes, merged whole (balance).
    /// </summary>
    [Setting("Crossbows are now FUN", Hint = "Crossbow range, accuracy and damage reworked. By Shahryar Saqib.", SubGroup = SmallModsGroup, VisibleWhen = nameof(Detail))]
    public bool FunCrossbows { get; set; } = true;

    /// <summary>
    /// Whether Cubic Cubes' change applies.
    /// </summary>
    [Setting("Cubic Cubes", Hint = "Nernbutt's Foodcubes³, merged (not its picture).", SubGroup = SmallModsGroup, VisibleWhen = nameof(Detail))]
    public bool CubicCubes { get; set; } = true;

    /// <summary>
    /// Cubic Cubes: Foodcube size.
    /// </summary>
    [Setting("Foodcube size", Hint = "Foodcubes take 2x2 slots instead of 3x2.", SubGroup = SmallModsGroup, VisibleWhen = nameof(CubicCubesShown))]
    public bool FoodcubeSize { get; set; } = true;

    /// <summary>
    /// #9 Drinkable Water (Workshop 1707613827, data/drinkablewater.json): its changes, merged whole (balance since 0.2.2, SmallModKinds; its data says quality of life).
    /// </summary>
    [Setting("Drinkable Water", Hint = "Water you can drink, with bigger water stores. By Freeasabird.", SubGroup = SmallModsGroup, VisibleWhen = nameof(Detail))]
    public bool DrinkableWater { get; set; } = true;

    /// <summary>
    /// #10 Economy and Food Rebalance with More Regional Pricing (Workshop 3342955812, data/econfood.json): its changes, merged whole (balance).
    /// </summary>
    [Setting("Economy and Food Rebalance with More Regional Pricing", Hint = "Food and trade prices rebalanced, by region. By Cian.", SubGroup = SmallModsGroup, VisibleWhen = nameof(Detail))]
    public bool EconomyFoodRebalance { get; set; } = true;

    /// <summary>
    /// #26 Enhanced Shopping Economy (Workshop 1581929438, data/shoppingecon.json): its changes, merged whole (balance).
    /// </summary>
    [Setting("Enhanced Shopping Economy", Hint = "NPCs shop and earn wages; a barkeeper start (new game). By Travbro.", SubGroup = SmallModsGroup, VisibleWhen = nameof(Detail))]
    public bool ShoppingEconomy { get; set; } = true;

    /// <summary>
    /// #35 Food For Everyone! (Workshop 1747566489, data/foodforeveryone.json, 0.3.0) (balance).
    /// </summary>
    [Setting("Food For Everyone!", Hint = "Nearly every NPC carries food that fits their class and region. By Squidstick.", SubGroup = SmallModsGroup, VisibleWhen = nameof(Detail))]
    public bool FoodForEveryone { get; set; } = true;

    /// <summary>
    /// #3 Forgiving Toughness (Workshop 3193815751, data/forgivingtoughness.json): its changes, merged whole (balance).
    /// </summary>
    [Setting("Forgiving Toughness", Hint = "Toughness's damage resistance range made more forgiving at low and high levels.", SubGroup = SmallModsGroup, VisibleWhen = nameof(Detail))]
    public bool ForgivingToughness { get; set; } = true;

    /// <summary>
    /// #24 General Balance Fixes (Workshop 1630352599, data/generalbalance.json): its changes, merged whole (balance).
    /// </summary>
    [Setting("General Balance Fixes", Hint = "Squads restock, bounties, animal drops, birds, hive blood, sounds (not its rain look). By FG.", SubGroup = SmallModsGroup, VisibleWhen = nameof(Detail))]
    public bool GeneralBalanceFixes { get; set; } = true;

    /// <summary>
    /// #19 Military Crossbowmen (Workshop 1576572699, data/crossbowmen.json): its changes, merged whole (balance).
    /// </summary>
    [Setting("Military Crossbowmen", Hint = "Crossbow soldiers in mercenary and army squads. By BLKCandy.", SubGroup = SmallModsGroup, VisibleWhen = nameof(Detail))]
    public bool MilitaryCrossbowmen { get; set; } = true;

    /// <summary>
    /// #12 More Skeletons (Workshop 2915784847, data/moreskeletons.json): its changes, merged whole (balance).
    /// </summary>
    [Setting("More Skeletons", Hint = "Recruitable skeletons more often in United Cities, Tech Hunter and Black Desert bars. By ShieldSnail.", SubGroup = SmallModsGroup, VisibleWhen = nameof(Detail))]
    public bool MoreSkeletons { get; set; } = true;

    /// <summary>
    /// #33 Noble Hunters: hive squads (Workshop 3240003628, data/noblesquads.json, 0.3.0) (balance).
    /// </summary>
    [Setting("Noble Hunters: hive squads", Hint = "New hive noble hunter squads in three regions; Noble Hunters of other races. By Souls.", SubGroup = SmallModsGroup, VisibleWhen = nameof(Detail))]
    public bool NobleHunterSquads { get; set; } = true;

    /// <summary>
    /// #32 NPC Purchasing Power (Workshop 3317646548, data/purchasingpower.json): its changes, merged whole (balance).
    /// </summary>
    [Setting("NPC Purchasing Power", Hint = "Civilian NPCs keep enough money to keep buying at shops. By Gravenwitch.", SubGroup = SmallModsGroup, VisibleWhen = nameof(Detail))]
    public bool PurchasingPower { get; set; } = true;

    /// <summary>
    /// #13 NPCs Have Skeleton Repair Kits (Workshop 1785085767, data/skeletonkits.json): its changes, merged whole (balance).
    /// </summary>
    [Setting("NPCs Have Skeleton Repair Kits", Hint = "NPCs carry and buy skeleton repair kits. By clione.", SubGroup = SmallModsGroup, VisibleWhen = nameof(Detail))]
    public bool SkeletonRepairKits { get; set; } = true;

    /// <summary>
    /// #17 Plate Jackets are Equal (Workshop 3126362105, data/platejackets.json): its changes, merged whole (balance).
    /// </summary>
    [Setting("Plate Jackets are Equal", Hint = "White and black plate jackets get the better of each other's stats. By SCARaw.", SubGroup = SmallModsGroup, VisibleWhen = nameof(Detail))]
    public bool PlateJacketsEqual { get; set; } = true;

    /// <summary>
    /// #31 Pocket Change 3.0 (Workshop 2773013218, data/pocketchange.json): its changes, merged whole (balance).
    /// </summary>
    [Setting("Pocket Change 3.0", Hint = "More NPCs carry some cats and small items to loot. By Huerta.", SubGroup = SmallModsGroup, VisibleWhen = nameof(Detail))]
    public bool PocketChange { get; set; } = true;

    /// <summary>
    /// #15 Prisoner Cages Now! (Workshop 2761238090, data/prisonercages.json): its changes, merged whole (balance since 0.2.2, SmallModKinds; its data says quality of life).
    /// </summary>
    [Setting("Prisoner Cages Now!", Hint = "Prisoner cages from the start, without the Imprisonment research. By NinjaBeest.", SubGroup = SmallModsGroup, VisibleWhen = nameof(Detail))]
    public bool PrisonerCages { get; set; } = true;

    /// <summary>
    /// #23 Profitable Slavery (Workshop 1621026948, data/profitableslavery.json): its changes, merged whole (balance).
    /// </summary>
    [Setting("Profitable Slavery", Hint = "Slaves sell for more; slaver shops and a slaver start (new game). By Semmy.", SubGroup = SmallModsGroup, VisibleWhen = nameof(Detail))]
    public bool ProfitableSlavery { get; set; } = true;

    /// <summary>
    /// #14 Sensible Slavers (Workshop 3033388232, data/sensibleslavers.json): its changes, merged whole (balance).
    /// </summary>
    [Setting("Sensible Slavers", Hint = "Slave hunters' recapture dialogue makes more sense. By Don Fuego.", SubGroup = SmallModsGroup, VisibleWhen = nameof(Detail))]
    public bool SensibleSlavers { get; set; } = true;

    /// <summary>
    /// #8 shoes become useful (Workshop 2717497633, data/usefulshoes.json): its changes, merged whole (balance).
    /// </summary>
    [Setting("shoes become useful", Hint = "Boots and shoes give movement or combat speed and better coverage. By liu.", SubGroup = SmallModsGroup, VisibleWhen = nameof(Detail))]
    public bool UsefulShoes { get; set; } = true;

    /// <summary>
    /// #7 Shops have more items (Lite) (Workshop 2207663571, data/shopsmoreitems.json): its changes, merged whole (balance).
    /// </summary>
    [Setting("Shops have more items (Lite)", Hint = "Shops stock more kinds of items and have more money. By Dryhand.", SubGroup = SmallModsGroup, VisibleWhen = nameof(Detail))]
    public bool ShopsMoreItems { get; set; } = true;

    /// <summary>
    /// Whether Storage Amount Doubled's changes apply.
    /// </summary>
    [Setting("Storage Amount Doubled", Hint = "Ever's mod, merged.", SubGroup = SmallModsGroup, VisibleWhen = nameof(Detail))]
    public bool StorageDoubled { get; set; } = true;

    /// <summary>
    /// Storage Amount Doubled: Storage amount doubled.
    /// </summary>
    [Setting("Storage amount doubled", Hint = "Twice the stacks in 68 storage buildings (on top of Forgotten Buildings).", SubGroup = SmallModsGroup,
        VisibleWhen = nameof(StorageDoubledShown))]
    public bool StorageAmountDoubled { get; set; } = true;

    /// <summary>
    /// #4 Stronger Unique Recruits (Workshop 3443328075, data/uniquerecruits.json): its changes, merged whole (balance).
    /// </summary>
    [Setting("Stronger Unique Recruits", Hint = "Unique recruits get better stats; you need 2 cats on you to start their dialogue. By Garmagic.", SubGroup = SmallModsGroup, VisibleWhen = nameof(Detail))]
    public bool StrongerUniqueRecruits { get; set; } = true;

    /// <summary>
    /// #34 Trade Routes Intensified (Workshop 1658170081, data/traderoutes.json, 0.3.0) (balance).
    /// </summary>
    [Setting("Trade Routes Intensified", Hint = "Regions pay more for what they lack and sell their own goods cheaper. By Jn.B.", SubGroup = SmallModsGroup, VisibleWhen = nameof(Detail))]
    public bool TradeRoutes { get; set; } = true;

    /// <summary>
    /// #1 Trade While Disguised (Workshop 3632920670, data/tradedisguised.json): its changes, merged whole (balance since 0.2.2, SmallModKinds; its data says quality of life).
    /// </summary>
    [Setting("Trade While Disguised", Hint = "Traders still deal with you while you are disguised. By crunk aint dead.", SubGroup = SmallModsGroup, VisibleWhen = nameof(Detail))]
    public bool TradeWhileDisguised { get; set; } = true;

    /// <summary>
    /// Whether Training Dummy (Attack Stat) Tweak's changes apply.
    /// </summary>
    [Setting("Training Dummy (Attack Stat) Tweak", Hint = "Kotegiri's mod, merged.", SubGroup = SmallModsGroup, VisibleWhen = nameof(Detail))]
    public bool TrainingDummy { get; set; } = true;

    /// <summary>
    /// Training Dummy (Attack Stat) Tweak: Training dummy levels (the mod's 3 melee dummies, and this mod's own sets giving the other training
    /// buildings the same caps by tier).
    /// </summary>
    [Setting("Training dummy levels", Hint = "Every trainer's tiers I-III train to Max Skill Level 14 / 24 / 34 (was 5-10 / 10-20 / 15-30).",
        SubGroup = SmallModsGroup, VisibleWhen = nameof(TrainingDummyShown))]
    public bool TrainingDummyLevels { get; set; } = true;

    /// <summary>
    /// #18 Viable Hive Soldiers (Workshop 1529918442, data/hivesoldiers.json): its changes, merged whole (balance).
    /// </summary>
    [Setting("Viable Hive Soldiers", Hint = "Hive soldier drones: better anatomy, dexterity, healing, weather immunity. By fettzwerg.", SubGroup = SmallModsGroup, VisibleWhen = nameof(Detail))]
    public bool ViableHiveSoldiers { get; set; } = true;

    /// <summary>
    /// #22 Weak Enemies' Squads (Workshop 1607917594, data/weakenemies.json): its changes, merged whole (balance).
    /// </summary>
    [Setting("Weak Enemies' Squads", Hint = "Adds weaker roaming squads to the world's spawn lists. By ( * ).", SubGroup = SmallModsGroup, VisibleWhen = nameof(Detail))]
    public bool WeakEnemySquads { get; set; } = true;

    #endregion

    #region Longer mercenary contracts

    /// <summary>
    /// Whether this mod's own longer mercenary contracts apply (data/longercontracts.json, written from the base game's data alone).
    /// </summary>
    [Setting("Longer mercenary contracts", Hint = "Mercenaries can also be hired for up to 16 days (bodyguards 4, 8, 16 days; outpost guards 10-16 "
        + "days), at the base game's own price per day.", SubGroup = ContractsGroup, Header = true)]
    public bool LongerContracts { get; set; } = true;

    #endregion

    #region Walls block lamp light

    /// <summary>
    /// Whether walls, floors, roofs and doors stop the light of the regular lamps (src/Lamps, 0.3.0).
    /// </summary>
    [Setting("Walls block lamp light", Hint = "Lamps no longer shine through walls, floors and doors. No ray tracing; steps aside while Lamp shadows is on.",
        SubGroup = LampGroup, Header = true)]
    public bool LampWalls { get; set; } = true;

    #endregion

    #region Kinds

    /// <summary>
    /// Whether bug fixes apply.
    /// </summary>
    [Setting("Fixes", Hint = "Changes that correct a bug or broken data.", SubGroup = KindGroup, VisibleWhen = nameof(Detail))]
    public bool Fixes { get; set; } = true;

    /// <summary>
    /// Whether gameplay and balance changes apply.
    /// </summary>
    [Setting("Balance changes", Hint = "Stats, AI, shops, factions, recruiting.", SubGroup = KindGroup, VisibleWhen = nameof(Detail))]
    public bool Balance { get; set; } = true;

    /// <summary>
    /// Whether quality-of-life and presentation changes apply.
    /// </summary>
    [Setting("Quality of life", Hint = "Storage sizes, blood, contracts, distant meshes.", SubGroup = KindGroup, VisibleWhen = nameof(Detail))]
    public bool QualityOfLife { get; set; } = true;

    #endregion

    #region Shidan's NPC gear

    /// <summary>
    /// Shidan: every change to NPC equipment, as one toggle.
    /// </summary>
    [Setting("Shidan's NPC gear", Hint = "Robot limbs, weapons, clothing and items on about 300 NPCs. Off in Fixes only and Balanced.",
        SubGroup = GearGroup, Header = true, VisibleWhen = nameof(Shidan))]
    public bool ShidanNpcGear { get; set; } = true;

    #endregion

    #region Troubleshooting

    /// <summary>
    /// Shows the troubleshooting helper's rows (always shown while it runs or has settings to put back).
    /// </summary>
    [Setting("Troubleshooting", Hint = "Shows the helper that finds which part of this mod causes a problem. Always shown while it runs.",
        SubGroup = TroubleGroup, Header = true)]
    public bool ShowTroubleshooting { get; set; }

    /// <summary>
    /// Where the helper is and what it found, or how to start it; read-only.
    /// </summary>
    [Setting("Status", Hint = "Where the helper is and what it found (read-only).", SubGroup = TroubleGroup, VisibleWhen = nameof(TroubleshootShown),
        MaxLength = ModSetting.MaxTextLength)]
    public string TroubleshootStatus
    {
        get => Shown.Status;
        set { }
    }

    /// <summary>
    /// What this start applied, skipped and switched off; read-only.
    /// </summary>
    [Setting("This start", Hint = "Applied, skipped and switched off at this start (read-only).", SubGroup = TroubleGroup,
        VisibleWhen = nameof(TroubleshootShown), MaxLength = 1000)]
    public string ThisStart
    {
        get => Shown.ThisStart;
        set { }
    }

    /// <summary>
    /// Starts the helper: saves the toggles, then turns off half of the headings (by edits) for the next start.
    /// </summary>
    [Setting("Troubleshoot a problem", Button = "Start", SubGroup = TroubleGroup, VisibleWhen = nameof(TroubleshootStartShown),
        Hint = "Saves your toggles and turns off half of the mod for the next start; restart, test, answer. Host or single player only.")]
    public Action StartTroubleshooting => () => Shown.Start?.Invoke();

    /// <summary>
    /// The answer that the problem still happens with this start's toggles.
    /// </summary>
    [Setting("Problem still there", Button = "Still there", SubGroup = TroubleGroup, VisibleWhen = nameof(TroubleshootAsking),
        Hint = "After restarting and testing. Sets the next step.")]
    public Action ProblemStillThere => () => Shown.Answer?.Invoke(false);

    /// <summary>
    /// The answer that the problem is gone with this start's toggles.
    /// </summary>
    [Setting("Problem gone", Button = "Gone", SubGroup = TroubleGroup, VisibleWhen = nameof(TroubleshootAsking),
        Hint = "After restarting and testing. Sets the next step.")]
    public Action ProblemGone => () => Shown.Answer?.Invoke(true);

    /// <summary>
    /// Puts back the toggles saved when the helper started, exactly, and ends it.
    /// </summary>
    [Setting("Restore my settings", Button = "Restore", SubGroup = TroubleGroup, VisibleWhen = nameof(TroubleshootRestorable),
        Hint = "Puts back the toggles and preset you had at Start, and ends troubleshooting." + Restart)]
    public Action RestoreMySettings => () => Shown.Restore?.Invoke();

    /// <summary>
    /// Shows the status and the result in full on the notice line and in the log.
    /// </summary>
    [Setting("Show the details", Button = "Show", SubGroup = TroubleGroup, VisibleWhen = nameof(TroubleshootShown),
        Hint = "Writes the status, the culprit's changes and this start's counts to the log.")]
    public Action ShowDetails => () => Shown.Show?.Invoke();

    /// <summary>
    /// The helper's saved toggles and progress (<see cref="TroubleshootState"/> as text), kept in <c>meitou.user.json</c> so a crash or quit
    /// loses nothing; never shown.
    /// </summary>
    [Setting("Troubleshooting state", Hint = "Kept by the helper.", SubGroup = TroubleGroup, VisibleWhen = nameof(Never),
        MaxLength = ModSetting.MaxTextLength)]
    public string TroubleshootState
    {
        get => _state;
        set
        {
            _state = value;
            State = Troubleshoot.TroubleshootState.Decode(value);
        }
    }

    /// <summary>
    /// The text of <see cref="TroubleshootState"/>.
    /// </summary>
    string _state = "";

    /// <summary>
    /// <see cref="TroubleshootState"/> read, or null when the helper is not running (or the text is not readable).
    /// </summary>
    public TroubleshootState? State { get; private set; }

    /// <summary>
    /// The texts of the read-only rows and the buttons' actions, set by the mod.
    /// </summary>
    internal TroubleshootTexts Shown { get; } = new();

    #endregion

    #region Shown when

    /// <summary>
    /// Whether the kind and heading toggles are listed: under Custom, or with <see cref="ShowAllToggles"/> on. Under a preset they hold its
    /// values, which <see cref="InForce"/> sums up.
    /// </summary>
    public bool Detail => ShowAllToggles || Preset == Presets.Custom;

    /// <summary>
    /// Shown: the Unofficial Patches' headings (listed, and the source on).
    /// </summary>
    public bool UpkShown => Detail && Upk;

    /// <summary>
    /// Shown: Shidan's headings.
    /// </summary>
    public bool ShidanShown => Detail && Shidan;

    /// <summary>
    /// Shown: Crunk's headings.
    /// </summary>
    public bool CrunkShown => Detail && Crunk;

    /// <summary>
    /// Shown: this mod's own headings.
    /// </summary>
    public bool MeitouShown => Detail && Meitou;

    /// <summary>
    /// Shown: the race rules one by one.
    /// </summary>
    public bool RulesShown => Detail && RaceRules;

    /// <summary>
    /// Shown: Fixed Farm Storage's heading.
    /// </summary>
    public bool FarmStorageShown => Detail && FarmStorage;

    /// <summary>
    /// Shown: Storage Amount Doubled's heading.
    /// </summary>
    public bool StorageDoubledShown => Detail && StorageDoubled;

    /// <summary>
    /// Shown: Cubic Cubes' heading.
    /// </summary>
    public bool CubicCubesShown => Detail && CubicCubes;

    /// <summary>
    /// Shown: Training Dummy (Attack Stat) Tweak's heading.
    /// </summary>
    public bool TrainingDummyShown => Detail && TrainingDummy;

    /// <summary>
    /// Shown: the original-mods warning, while one is loaded (a merged storage or item mod only while its source and heading are on).
    /// </summary>
    public bool WarningShown => Warning.Length > 0;

    /// <summary>
    /// Shown: the troubleshooting rows (opened, running, or settings to put back).
    /// </summary>
    public bool TroubleshootShown => ShowTroubleshooting || State is not null || Shown.HasBackup;

    /// <summary>
    /// Whether the helper is not running.
    /// </summary>
    public bool TroubleshootIdle => State is null;

    /// <summary>
    /// Shown: the Start button (the rows shown and the helper not running).
    /// </summary>
    public bool TroubleshootStartShown => TroubleshootShown && TroubleshootIdle;

    /// <summary>
    /// Shown while the helper waits for an answer.
    /// </summary>
    public bool TroubleshootAsking => State is { Done: false };

    /// <summary>
    /// Shown while there are saved toggles to put back.
    /// </summary>
    public bool TroubleshootRestorable => State is not null || Shown.HasBackup;

    /// <summary>
    /// Never true: hides the state row.
    /// </summary>
    public bool Never => false;

    #endregion

    #region Summary

    /// <summary>
    /// The sources' short names, by toggle key, in page order.
    /// </summary>
    static readonly (string Key, string Name)[] SourceNames =
    [
        (nameof(Upk), "UPK"), (nameof(Shidan), "Shidan"), (nameof(Crunk), "Crunk"), (nameof(Meitou), "own fixes"), (nameof(RaceRules), "race rules"),
        (nameof(LongerContracts), "longer contracts"), (nameof(LampWalls), "walls block lamp light"),
    ];

    /// <summary>
    /// The kinds' names, by toggle key.
    /// </summary>
    static readonly (string Key, string Name)[] KindNames =
        [(nameof(Fixes), "fixes"), (nameof(Balance), "balance"), (nameof(QualityOfLife), "quality of life")];

    /// <summary>
    /// The <see cref="InForce"/> line: the preset, then <see cref="Toggled"/>. For example "Fixes only: all sources but longer contracts; fixes;
    /// 26 of 40 headings on; 2 of 33 small mods on; NPC gear off."
    /// </summary>
    public string Summary() => $"{Preset}: {Toggled()}";

    /// <summary>
    /// The sources and kinds on, how many headings are on, how many of the small mods (<see cref="SmallModKinds"/>; counted, not named, since
    /// the presets switch them by kind) and the NPC gear.
    /// </summary>
    public string Toggled()
    {
        var off = SourceNames.Where(s => !Get(s.Key)).Select(s => s.Name).ToList();
        string sources = off.Count == 0 ? "all sources" : off.Count == SourceNames.Length ? "no source" : "all sources but " + string.Join(", ", off);
        var kinds = KindNames.Where(k => Get(k.Key)).Select(k => k.Name).ToList();
        string kindText = kinds.Count == KindNames.Length ? "all kinds" : kinds.Count == 0 ? "no kind" : string.Join(", ", kinds);
        var headings = Toggles.Where(t => t.Scope == ToggleScope.Heading && t.Key != nameof(ShidanNpcGear)).ToList();
        int on = headings.Count(t => Get(t.Key));
        int small = SmallModKinds.Keys.Count(Get);
        return $"{sources}; {kindText}; {on} of {headings.Count} headings on; {small} of {SmallModKinds.Keys.Count} small mods on; "
            + $"NPC gear {(ShidanNpcGear ? "on" : "off")}.";
    }

    #endregion

    #region Toggles

    /// <summary>
    /// Every toggle: its property, what it switches (a source, a kind or one source's heading) and the names it matches.
    /// </summary>
    public static readonly IReadOnlyList<Toggle> Toggles =
    [
        new(nameof(Upk), ToggleScope.Source, "upk", ""),
        new(nameof(Shidan), ToggleScope.Source, "shidan", ""),
        new(nameof(Crunk), ToggleScope.Source, "crunk", ""),
        new(nameof(Meitou), ToggleScope.Source, "meitou", ""),
        new(nameof(RaceRules), ToggleScope.Source, RuleSets.Source, ""),
        new(nameof(Fixes), ToggleScope.Kind, "", Kinds.Fix),
        new(nameof(Balance), ToggleScope.Kind, "", Kinds.Balance),
        new(nameof(QualityOfLife), ToggleScope.Kind, "", Kinds.Qol),
        new(nameof(UpkBuildings), ToggleScope.Heading, "upk", "Buildings"),
        new(nameof(UpkCharacters), ToggleScope.Heading, "upk", "Characters"),
        new(nameof(UpkClothing), ToggleScope.Heading, "upk", "Clothing/Armour"),
        new(nameof(UpkEnvironment), ToggleScope.Heading, "upk", "Environment/Map"),
        new(nameof(UpkFactions), ToggleScope.Heading, "upk", "Factions"),
        new(nameof(UpkGameplay), ToggleScope.Heading, "upk", "Gameplay"),
        new(nameof(UpkGraphical), ToggleScope.Heading, "upk", "Graphical"),
        new(nameof(UpkItems), ToggleScope.Heading, "upk", "Items/Weapons"),
        new(nameof(UpkRaces), ToggleScope.Heading, "upk", "Races"),
        new(nameof(UpkResearch), ToggleScope.Heading, "upk", "Research"),
        new(nameof(ShidanNpcGear), ToggleScope.Heading, "shidan", "NPC gear"),
        new(nameof(ShidanBuildings), ToggleScope.Heading, "shidan", "Buildings"),
        new(nameof(ShidanCharacters), ToggleScope.Heading, "shidan", "Characters"),
        new(nameof(ShidanFactions), ToggleScope.Heading, "shidan", "Factions"),
        new(nameof(ShidanGameplay), ToggleScope.Heading, "shidan", "Gameplay"),
        new(nameof(ShidanItems), ToggleScope.Heading, "shidan", "Items/Weapons"),
        new(nameof(CrunkAi), ToggleScope.Heading, "crunk", "AI"),
        new(nameof(CrunkAnimals), ToggleScope.Heading, "crunk", "Animals"),
        new(nameof(CrunkCrafting), ToggleScope.Heading, "crunk", "Crafting/Industry"),
        new(nameof(CrunkDialogue), ToggleScope.Heading, "crunk", "Dialogue Conditions"),
        new(nameof(CrunkEconomy), ToggleScope.Heading, "crunk", "Economy"),
        new(nameof(CrunkFaction), ToggleScope.Heading, "crunk", "Faction"),
        new(nameof(CrunkFood), ToggleScope.Heading, "crunk", "Food"),
        new(nameof(CrunkMisc), ToggleScope.Heading, "crunk", "Misc"),
        new(nameof(CrunkNoGo), ToggleScope.Heading, "crunk", "No-Go Zones"),
        new(nameof(CrunkNpcs), ToggleScope.Heading, "crunk", "NPCs"),
        new(nameof(CrunkOptimizations), ToggleScope.Heading, "crunk", "Optimizations"),
        new(nameof(CrunkRaces), ToggleScope.Heading, "crunk", "Races"),
        new(nameof(CrunkRecruits), ToggleScope.Heading, "crunk", "Recruits"),
        new(nameof(MeitouAi), ToggleScope.Heading, "meitou", "AI"),
        new(nameof(MeitouText), ToggleScope.Heading, "meitou", "Text"),
        new(nameof(FarmStorage), ToggleScope.Source, "farmstorage", ""),
        new(nameof(StorageDoubled), ToggleScope.Source, "storagedoubled", ""),
        new(nameof(CubicCubes), ToggleScope.Source, "cubiccubes", ""),
        new(nameof(TrainingDummy), ToggleScope.Source, "trainingdummy", ""),
        new(nameof(FarmStorageSizes), ToggleScope.Heading, "farmstorage", "Farm storage sizes"),
        new(nameof(StorageAmountDoubled), ToggleScope.Heading, "storagedoubled", "Storage amount doubled"),
        new(nameof(FoodcubeSize), ToggleScope.Heading, "cubiccubes", "Foodcube size"),
        new(nameof(TrainingDummyLevels), ToggleScope.Heading, "trainingdummy", "Training dummy levels"),
        // 0.2.0: the small mods merged whole (SmallModsGroup) and this mod's own longer mercenary contracts.
        new(nameof(GeneralBalanceFixes), ToggleScope.Source, "generalbalance", ""),
        new(nameof(WeakEnemySquads), ToggleScope.Source, "weakenemies", ""),
        new(nameof(ViableHiveSoldiers), ToggleScope.Source, "hivesoldiers", ""),
        new(nameof(VanillaArmorColors), ToggleScope.Source, "armorcolors", ""),
        new(nameof(MilitaryCrossbowmen), ToggleScope.Source, "crossbowmen", ""),
        new(nameof(ForgivingToughness), ToggleScope.Source, "forgivingtoughness", ""),
        new(nameof(TradeWhileDisguised), ToggleScope.Source, "tradedisguised", ""),
        new(nameof(StrongerUniqueRecruits), ToggleScope.Source, "uniquerecruits", ""),
        new(nameof(StrongerGates), ToggleScope.Source, "strongergates", ""),
        new(nameof(SplintKits), ToggleScope.Source, "splints", ""),
        new(nameof(CheaperCopper), ToggleScope.Source, "cheapcopper", ""),
        new(nameof(SensibleSlavers), ToggleScope.Source, "sensibleslavers", ""),
        new(nameof(PrisonerCages), ToggleScope.Source, "prisonercages", ""),
        new(nameof(PlateJacketsEqual), ToggleScope.Source, "platejackets", ""),
        new(nameof(MoreSkeletons), ToggleScope.Source, "moreskeletons", ""),
        new(nameof(AntiSneak), ToggleScope.Source, "antisneak", ""),
        new(nameof(AntiAssassinate), ToggleScope.Source, "antiassassinate", ""),
        // 0.2.3: now "Bigger mine storage"; key and source kept so saved settings keep their value.
        new(nameof(HardLaborStrength), ToggleScope.Source, "hardlabor", ""),
        new(nameof(FunCrossbows), ToggleScope.Source, "funcrossbows", ""),
        new(nameof(DrinkableWater), ToggleScope.Source, "drinkablewater", ""),
        new(nameof(UsefulShoes), ToggleScope.Source, "usefulshoes", ""),
        new(nameof(ShoppingEconomy), ToggleScope.Source, "shoppingecon", ""),
        new(nameof(PurchasingPower), ToggleScope.Source, "purchasingpower", ""),
        new(nameof(EconomyFoodRebalance), ToggleScope.Source, "econfood", ""),
        new(nameof(ShopsMoreItems), ToggleScope.Source, "shopsmoreitems", ""),
        new(nameof(PocketChange), ToggleScope.Source, "pocketchange", ""),
        new(nameof(SkeletonRepairKits), ToggleScope.Source, "skeletonkits", ""),
        new(nameof(LetsTalk), ToggleScope.Source, "letstalk", ""),
        new(nameof(ProfitableSlavery), ToggleScope.Source, "profitableslavery", ""),
        new(nameof(NobleHunterShoes), ToggleScope.Source, "nobleshoes", ""),
        new(nameof(NobleHunterSquads), ToggleScope.Source, "noblesquads", ""),
        new(nameof(TradeRoutes), ToggleScope.Source, "traderoutes", ""),
        new(nameof(FoodForEveryone), ToggleScope.Source, "foodforeveryone", ""),
        new(nameof(BackpackDistribution), ToggleScope.Source, "backpacks", ""),
        new(nameof(GorilloFur), ToggleScope.Source, "gorillofur", ""),
        // Code, not record changes: no data file, so every preset keeps them on.
        new(nameof(CoastZones), ToggleScope.Source, "coastzones", ""),
        new(nameof(LampWalls), ToggleScope.Source, "lampwalls", ""),
        new(nameof(LongerContracts), ToggleScope.Source, "longercontracts", ""),
        .. Rules.RaceRules.All.Select(r => new Toggle("Rule" + r.Key, ToggleScope.Heading, RuleSets.Source, r.Heading)),
    ];

    /// <summary>
    /// The toggles' properties by key.
    /// </summary>
    static readonly Dictionary<string, PropertyInfo> Properties =
        Toggles.ToDictionary(t => t.Key, t => typeof(PatchSettings).GetProperty(t.Key)!, StringComparer.Ordinal);

    /// <summary>
    /// The toggle of each source, kind and heading.
    /// </summary>
    static readonly Dictionary<(ToggleScope, string, string), string> KeyOf =
        Toggles.ToDictionary(t => (t.Scope, t.Source, t.Name), t => t.Key);

    /// <summary>
    /// Whether toggle <paramref name="key"/> is on.
    /// </summary>
    public bool Get(string key) => (bool)Properties[key].GetValue(this)!;

    /// <summary>
    /// Sets toggle <paramref name="key"/> (the object only: the Mods page's values go through <c>ModSetting.Set</c>).
    /// </summary>
    public void Set(string key, bool on) => Properties[key].SetValue(this, on);

    /// <summary>
    /// The key of the toggle of <paramref name="source"/>'s heading <paramref name="category"/>, or null when it has none.
    /// </summary>
    public static string? HeadingKey(string source, string category) => KeyOf.GetValueOrDefault((ToggleScope.Heading, source, category));

    /// <summary>
    /// The key of the toggle of <paramref name="source"/>, or null when it has none.
    /// </summary>
    public static string? SourceKey(string source) => KeyOf.GetValueOrDefault((ToggleScope.Source, source, ""));

    /// <summary>
    /// Whether <paramref name="source"/> is on; null for a source without a toggle.
    /// </summary>
    public bool? SourceOn(string source) => On(ToggleScope.Source, source, "");

    /// <summary>
    /// Whether <paramref name="kind"/> is on; null for a kind without a toggle.
    /// </summary>
    public bool? KindOn(string kind) => On(ToggleScope.Kind, "", kind);

    /// <summary>
    /// Whether <paramref name="source"/>'s heading <paramref name="category"/> is on; null for a heading without a toggle.
    /// </summary>
    public bool? CategoryOn(string source, string category) => On(ToggleScope.Heading, source, category);

    /// <summary>
    /// Whether the toggles let <paramref name="set"/> apply: its source, kind and heading are on (one without a toggle counts as on).
    /// </summary>
    public bool Includes(ChangeSet set) =>
        SourceOn(set.Source) != false && KindOn(set.Kind) != false && CategoryOn(set.Source, set.Category) != false;

    /// <summary>
    /// Every toggle's value and the preset, as the Mods page keeps them (invariant text by key).
    /// </summary>
    public Dictionary<string, string> Snapshot()
    {
        var values = Toggles.ToDictionary(t => t.Key, t => Get(t.Key) ? "true" : "false", StringComparer.Ordinal);
        values[nameof(Preset)] = Preset;
        return values;
    }

    /// <summary>
    /// Settings holding <paramref name="values"/> (<see cref="Snapshot"/>'s form) over the defaults; an unknown key or unreadable value is passed
    /// over.
    /// </summary>
    public static PatchSettings From(IReadOnlyDictionary<string, string> values)
    {
        var settings = new PatchSettings();
        foreach (var (key, text) in values)
        {
            if (Properties.ContainsKey(key) && bool.TryParse(text, out bool on)) settings.Set(key, on);
            else if (key == nameof(Preset) && Presets.All.Contains(text)) settings.Preset = text;
        }
        return settings;
    }

    /// <summary>
    /// The value of the toggle of <paramref name="scope"/>, <paramref name="source"/> and <paramref name="name"/>; null when there is none.
    /// </summary>
    bool? On(ToggleScope scope, string source, string name) => KeyOf.TryGetValue((scope, source, name), out string? key) ? Get(key) : null;

    #endregion
}

/// <summary>
/// What a toggle switches.
/// </summary>
public enum ToggleScope
{
    /// <summary>
    /// One source mod.
    /// </summary>
    Source,

    /// <summary>
    /// One kind of change.
    /// </summary>
    Kind,

    /// <summary>
    /// One heading of one source.
    /// </summary>
    Heading,
}

/// <summary>
/// One toggle: its property name, what it switches, the source (empty for a kind) and the kind or heading name (empty for a source).
/// </summary>
public sealed record Toggle(string Key, ToggleScope Scope, string Source, string Name);

/// <summary>
/// The texts the troubleshooting rows show and the actions of their buttons, set by the mod on the interface's thread.
/// </summary>
sealed class TroubleshootTexts
{
    /// <summary>
    /// The "Troubleshooting" row.
    /// </summary>
    public string Status { get; set; } = "";

    /// <summary>
    /// The "This start" row.
    /// </summary>
    public string ThisStart { get; set; } = "";

    /// <summary>
    /// The mod files loaded at this start, for the "Warning" row (<see cref="Ui.OriginalMods.Warned"/>).
    /// </summary>
    public IReadOnlyCollection<string> Loaded { get; set; } = [];

    /// <summary>
    /// Whether the backup preset of the saved toggles exists (so Restore stays offered after the page's Restore defaults).
    /// </summary>
    public bool HasBackup { get; set; }

    /// <summary>
    /// The Start button's action.
    /// </summary>
    public Action? Start { get; set; }

    /// <summary>
    /// The answer buttons' action: true for "gone".
    /// </summary>
    public Action<bool>? Answer { get; set; }

    /// <summary>
    /// The Restore button's action.
    /// </summary>
    public Action? Restore { get; set; }

    /// <summary>
    /// The Show button's action.
    /// </summary>
    public Action? Show { get; set; }
}
