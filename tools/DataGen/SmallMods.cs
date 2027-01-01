using KenshiPatchesAndFixesMeitou.Model;
using Meitou.Data;
using Meitou.Data.Fcs;

namespace DataGen;

/// <summary>
/// One small mod taken in whole (0.2.0): its number in the design report (PathfindingLab/results/patches-design-report.md, section B), its source
/// key (the data file <c>data/&lt;key&gt;.json</c> and its settings row), its Workshop title, the author its <c>.mod</c> header names, its Workshop
/// item and <c>.mod</c> file, the kind of change, and the settings row's hint.
/// </summary>
sealed record SmallMod(int Number, string Key, string Title, string Author, string WorkshopId, string File, string Kind, string Hint)
{
    /// <summary>
    /// The edits of the file this source takes (null: all of them): a mod whose changes are of two kinds is two sources.
    /// </summary>
    public Func<Edit, bool>? Take { get; init; }

    /// <summary>
    /// The mod's name as <c>LoadOrder.FindMods</c> keys it: its file name without <c>.mod</c>.
    /// </summary>
    public string Stem => Path.GetFileNameWithoutExtension(File);

    /// <summary>
    /// The Workshop page.
    /// </summary>
    public string Link => $"https://steamcommunity.com/sharedfiles/filedetails/?id={WorkshopId}";

    /// <summary>
    /// "Title, by Author" (the author left out when the header names none).
    /// </summary>
    public string Credit => Author.Length == 0 ? Title : $"{Title}, by {Author}";
}

/// <summary>
/// How a small mod's edit stands against an installed mod outside this one that sets the same key to another value (design report section C).
/// </summary>
enum ExternalMode
{
    /// <summary>
    /// The small mod's value wins, as it does today (it loads after that mod): the edit builds on that mod's value
    /// (<see cref="Edit.BuildsOn"/>), so with the small mod removed and that mod still loaded the edit still applies.
    /// </summary>
    BuildsOn,

    /// <summary>
    /// The other mod's value wins: the edit goes in a change set of its own, so while that mod is loaded only that set is skipped and the rest
    /// of the record's changes still apply.
    /// </summary>
    Split,
}

/// <summary>
/// One decided external conflict group: the user's decision number, the small mod, the other mod's file, what is done, and how many keys the
/// design study found (generation stops when the count differs, so a new version of either mod is reviewed).
/// </summary>
sealed record ExternalRule(string Number, string Source, string OtherMod, ExternalMode Mode, int Keys, string Why);

/// <summary>
/// One decided conflict inside this mod's data (a small mod against a compilation, or two small mods): the decision number, the conflicts it
/// matches, the winning source for each, and how many conflicts it must match.
/// </summary>
sealed record InternalRule(string Number, string Why, Func<Conflict, bool> Match, Func<Conflict, string> Winner, int Count);

/// <summary>
/// The 29 small mods taken in whole in 0.2.0, read from the Workshop folder (carried from the earlier data once uninstalled), each one data file
/// and one settings row ("Small mods"). Their edits run through <see cref="Statements.Read"/> and <see cref="ChangeSets.Build"/> like the
/// compilations', so added and removed records and new list entries are carried; an edit naming a file only the mod's folder holds is left out
/// with its set (<see cref="Assets"/>). Every conflict is decided here, each rule commented with the user's decision number from the design
/// report (2026-12-24); generation stops on any conflict no rule decides.
/// </summary>
static class SmallMods
{
    #region The mods

    /// <summary>
    /// The file both Noble Hunter sources read.
    /// </summary>
    const string NobleHunterFile = "Noble Hunter wear Footwear now.mod";

    /// <summary>
    /// Whether <paramref name="e"/> puts the sandals on the base game's Noble Hunter.
    /// </summary>
    static bool IsNobleShoes(Edit e) => e.Op == EditOps.Reference && e.List == "clothing";

    /// <summary>
    /// The 29, in merge order: the order they load in today (the user's mods.cfg), so equal-key ties resolve as now. Not merged: #2 More Mercenary
    /// Contract Options (its page forbids re-uploading: replaced by this mod's own <see cref="Contracts"/>), #27 Fixing Clipping Issues and #29
    /// Minor Mesh Fixes (their meshes cannot be carried by data): they stay standalone mods (decisions D1, D2, D6).
    /// </summary>
    public static readonly SmallMod[] All =
    [
        new(24, "generalbalance", "General Balance Fixes", "FG", "1630352599", "General Balance Fixes.mod", Kinds.Balance,
            "Squads restock, bounties, animal drops, birds, hive blood, sounds (not its rain look)."),
        new(22, "weakenemies", "Weak Enemies' Squads", "( * )", "1607917594", "WeakEnemiesSquads.mod", Kinds.Balance,
            "Adds weaker roaming squads to the world's spawn lists."),
        new(18, "hivesoldiers", "Viable Hive Soldiers", "fettzwerg", "1529918442", "Viable Hive Soldier Drone.mod", Kinds.Balance,
            "Hive soldier drones: better anatomy, dexterity, healing, weather immunity."),
        new(30, "armorcolors", "Vanilla Armor Colors", "SCARaw", "3124062540", "Vanilla Armor Colors.mod", Kinds.Qol,
            "25 armours take dye colours instead of ignoring them."),
        new(19, "crossbowmen", "Military Crossbowmen", "BLKCandy", "1576572699", "Military Crossbowmen.mod", Kinds.Balance,
            "Crossbow soldiers in mercenary and army squads."),
        new(3, "forgivingtoughness", "Forgiving Toughness", "", "3193815751", "forgivingtoughness.mod", Kinds.Balance,
            "Toughness's damage resistance range made more forgiving at low and high levels."),
        new(1, "tradedisguised", "Trade While Disguised", "crunk aint dead", "3632920670", "Trade While Disguised.mod", Kinds.Qol,
            "Traders still deal with you while you are disguised."),
        new(4, "uniquerecruits", "Stronger Unique Recruits", "Garmagic", "3443328075", "Stronger Unique Recruits.mod", Kinds.Balance,
            "Unique recruits get better stats; you need 2 cats on you to start their dialogue."),
        new(16, "strongergates", "2x Gate Strength", "Copper", "1709397606", "defensivegates.mod", Kinds.Balance,
            "Defensive gates cost more materials and are twice as strong."),
        new(28, "splints", "NPCs actually use their Splint Kits", "FrankieWuzHere", "2914423253", "Splints.mod", Kinds.Fix,
            "NPCs splint wounds in 6 more AI packages (the rest come with the Unofficial Patches)."),
        new(11, "cheapcopper", "Copper prices 50% lower", "MandalfTheGreen", "3387620331", "SlightlyHarderKenshi-Copper50.mod", Kinds.Balance,
            "Copper ore is worth half as much."),
        new(14, "sensibleslavers", "Sensible Slavers", "Don Fuego", "3033388232", "Sensible Slavers.mod", Kinds.Balance,
            "Slave hunters' recapture dialogue makes more sense."),
        new(15, "prisonercages", "Prisoner Cages Now!", "NinjaBeest", "2761238090", "Prisoner Cage Now!.mod", Kinds.Qol,
            "Prisoner cages from the start, without the Imprisonment research."),
        new(17, "platejackets", "Plate Jackets are Equal", "SCARaw", "3126362105", "Plate Jackers are Equal.mod", Kinds.Balance,
            "White and black plate jackets get the better of each other's stats."),
        new(12, "moreskeletons", "More Skeletons", "ShieldSnail", "2915784847", "More skeletons in bars.mod", Kinds.Balance,
            "Recruitable skeletons more often in United Cities, Tech Hunter and Black Desert bars."),
        new(5, "antisneak", "Complex AI - Anti-Sneak", "crunk aint dead", "3466377079", "CAI Anti-Sneak.mod", Kinds.Balance,
            "Shopkeepers and squads react to sneaking in their shops and camps."),
        new(6, "antiassassinate", "Complex AI - Anti-Assassinate", "crunk aint dead", "3467763726", "CAI Anti-Assassinate.mod", Kinds.Fix,
            "NPCs react to assassination attempts on them."),
        new(21, "hardlabor", "Hard labor uses strength", "lucidmadness", "1450242948", "Hard labor uses strength.mod", Kinds.Balance,
            "Hand mines hold 50 instead of 5-10 (drills on the same jobs too)."),
        new(20, "funcrossbows", "Crossbows are now FUN", "Shahryar Saqib", "1354878627", "Crossbows are more interesting.mod", Kinds.Balance,
            "Crossbow range, accuracy and damage reworked."),
        new(9, "drinkablewater", "Drinkable Water", "Freeasabird", "1707613827", "Drinkable Water.mod", Kinds.Qol,
            "Water you can drink, with bigger water stores."),
        new(8, "usefulshoes", "shoes become useful", "liu", "2717497633", "shoes become useful.mod", Kinds.Balance,
            "Boots and shoes give movement or combat speed and better coverage."),
        new(26, "shoppingecon", "Enhanced Shopping Economy", "Travbro", "1581929438", "shoppingecon.mod", Kinds.Balance,
            "NPCs shop and earn wages; a barkeeper start (new game)."),
        new(32, "purchasingpower", "NPC Purchasing Power", "Gravenwitch", "3317646548", "NPCPurchasingPower.mod", Kinds.Balance,
            "Civilian NPCs keep enough money to keep buying at shops."),
        new(10, "econfood", "Economy and Food Rebalance with More Regional Pricing", "Cian", "3342955812",
            "Economy and Food Rebalance with More Regional Pricing.mod", Kinds.Balance, "Food and trade prices rebalanced, by region."),
        new(7, "shopsmoreitems", "Shops have more items (Lite)", "Dryhand", "2207663571", "Shops have more items(Lite).mod", Kinds.Balance,
            "Shops stock more kinds of items and have more money."),
        new(31, "pocketchange", "Pocket Change 3.0", "Huerta", "2773013218", "Pocket Change 3.0.mod", Kinds.Balance,
            "More NPCs carry some cats and small items to loot."),
        new(13, "skeletonkits", "NPCs Have Skeleton Repair Kits", "clione", "1785085767", "NPCs Have Skeleton Repair Kits.mod", Kinds.Balance,
            "NPCs carry and buy skeleton repair kits."),
        new(25, "letstalk", "Let's Talk", "BLKCandy", "1575316590", "Let's Talk.mod", Kinds.Qol,
            "NPCs repeat their lines less often."),
        new(23, "profitableslavery", "Profitable Slavery", "Semmy", "1621026948", "Profitable Slavery.mod", Kinds.Balance,
            "Slaves sell for more; slaver shops and a slaver start (new game)."),
        // 0.3.0 (the user, 2027-01-01). Noble Hunter's sandals are a fix, its races and new hive squads balance, so it is two sources.
        new(33, "nobleshoes", "Noble Hunter Wear Footwear Now!", "Souls.", "3240003628", NobleHunterFile, Kinds.Fix,
            "Noble Hunters wear wooden sandals instead of going barefoot.") { Take = IsNobleShoes },
        new(33, "noblesquads", "Noble Hunter Wear Footwear Now!: hive squads", "Souls.", "3240003628", NobleHunterFile, Kinds.Balance,
            "New hive noble hunter squads roam three regions; Noble Hunters can be other races.") { Take = e => !IsNobleShoes(e) },
        new(34, "traderoutes", "Trade Routes Intensified", "Jn.B", "1658170081", "Trade Prices.mod", Kinds.Balance,
            "Regions pay more for what they lack and sell their own goods cheaper."),
        new(35, "foodforeveryone", "Food For Everyone!", "Squidstick", "1747566489", "Food4Everyone.mod", Kinds.Balance,
            "Nearly every NPC carries food that fits their class and region."),
        new(36, "backpacks", "Backpack Distribution", "BLKCandy", "1587201079", "Backpack Distribution.mod", Kinds.Balance,
            "Caravans, mercenaries, drifters and travellers wear backpacks."),
    ];

    /// <summary>
    /// The small mods by key.
    /// </summary>
    public static readonly Dictionary<string, SmallMod> ByKey = All.ToDictionary(m => m.Key, StringComparer.Ordinal);

    /// <summary>
    /// The three compilations' keys.
    /// </summary>
    static readonly HashSet<string> Compilations = ["upk", "shidan", "crunk"];

    /// <summary>
    /// The data file's left-out lines that are not about files, per source.
    /// </summary>
    static readonly Dictionary<string, string> LeftOutLines = new(StringComparer.Ordinal)
    {
        // D3: General Balance Fixes' six rain particle scripts replace the base game's by file name; no record names them. The rain look is
        // the separate mod 1630021836 its description links.
        ["generalbalance"] = "generalbalance: its six rain particle scripts (files that replace the base game's by name; decision D3). The rain "
            + "look is the separate mod 1630021836.",
        ["splints"] = "splints: its own 'Splint' AI task and its entries on the 14 AI packages the Unofficial Patches already gives the identical "
            + "task (decision 11a); its 12 entries on the other 6 packages point at the Unofficial Patches' task instead.",
    };

    #endregion

    #region Decisions

    /// <summary>
    /// The external conflicts found by the design study and decided by the user, by the key counts it found (the "No decision needed" ones are
    /// split as decision 19b asks, so the rest of their records still applies and the merge changes nothing there).
    /// </summary>
    public static readonly ExternalRule[] ExternalRules =
    [
        // 1a: Economy and Food Rebalance keeps its trade prices over Trade Routes Intensified (Trade Prices.mod), as today.
        new("1a", "econfood", "Trade Prices.mod", ExternalMode.BuildsOn, 15, "keeps its own trade price over Trade Prices.mod's, as today"),
        // 5a: Shops have more items keeps its values over Trade Prices and Shinobi Trader Expanded, as today.
        new("5a", "shopsmoreitems", "Trade Prices.mod", ExternalMode.BuildsOn, 6, "keeps its own value over Trade Prices.mod's, as today"),
        new("5a", "shopsmoreitems", "Shinobi Trader Expanded.mod", ExternalMode.BuildsOn, 2,
            "keeps its own value over Shinobi Trader Expanded.mod's, as today"),
        // 6b: Enhanced Shopping Economy and NPC Purchasing Power against LivingWorld: only the fields LivingWorld sets are skipped.
        new("6b", "shoppingecon", "LivingWorld.mod", ExternalMode.Split, 10, "LivingWorld.mod's value stays, as today; only this edit gives way"),
        new("6b", "purchasingpower", "LivingWorld.mod", ExternalMode.Split, 1, "LivingWorld.mod's value stays, as today; only this edit gives way"),
        // 7a: Profitable Slavery keeps its South Hive buy values over Dialogue Expanded, as today.
        new("7a", "profitableslavery", "Dialogue Expanded.mod", ExternalMode.BuildsOn, 3, "keeps its own value over Dialogue Expanded.mod's, as today"),
        // 8b: Backpack Distribution wins over Profitable Slavery for the Slaver Caravan Boss's backpack (the one deliberate change from today).
        new("8b", "profitableslavery", "Backpack Distribution.mod", ExternalMode.Split, 1,
            "Backpack Distribution.mod's backpack stays (decision 8b, a change from today, where Profitable Slavery removed it)"),
        // 9b: Military Crossbowmen against LivingWorld's Mercenary patrol squads: split.
        new("9b", "crossbowmen", "LivingWorld.mod", ExternalMode.Split, 4, "LivingWorld.mod's value stays, as today; only this edit gives way"),
        // 16: General Balance Fixes against LivingWorld and Blood Raiders bounties: split.
        new("16", "generalbalance", "LivingWorld.mod", ExternalMode.Split, 3, "LivingWorld.mod's value stays, as today; only this edit gives way"),
        new("16", "generalbalance", "Minor Faction Overhaul - Blood Raiders.mod", ExternalMode.Split, 1,
            "Minor Faction Overhaul - Blood Raiders.mod's value stays, as today; only this edit gives way"),
        // 17a: Pocket Change keeps its Dried Fish over Food4Everyone, as today.
        new("17a", "pocketchange", "Food4Everyone.mod", ExternalMode.BuildsOn, 1, "keeps its own value over Food4Everyone.mod's, as today"),
        // 19b, "No decision needed" in the report (the other mod wins today and after): split too, so the rest of the record still applies.
        new("19b", "letstalk", "Dialogue Expanded.mod", ExternalMode.Split, 17, "Dialogue Expanded.mod's value stays, as today; only this edit gives way"),
        new("19b", "weakenemies", "Cannibal_Expansion.mod", ExternalMode.Split, 1, "Cannibal_Expansion.mod's value stays, as today; only this edit gives way"),
        new("19b", "uniquerecruits", "RadiantFaces.mod", ExternalMode.Split, 2, "RadiantFaces.mod's value stays, as today; only this edit gives way"),
        new("19b", "shopsmoreitems", "Minor Faction Overhaul - Black Dragon Ninjas.mod", ExternalMode.Split, 1,
            "Minor Faction Overhaul - Black Dragon Ninjas.mod's value stays, as today; only this edit gives way"),
        new("19b", "shopsmoreitems", "New Weapons Dissemination Mod.mod", ExternalMode.Split, 3,
            "New Weapons Dissemination Mod.mod's value stays, as today; only this edit gives way"),
    ];

    /// <summary>
    /// The conflicts inside the data and who wins each.
    /// </summary>
    public static readonly InternalRule[] InternalRules =
    [
        // 2a: Drinkable Water vs Economy and Food Rebalance, Raw Meat 'value': Economy and Food Rebalance's 300, as today.
        new("2a", "Raw Meat's value: Economy and Food Rebalance's, as today",
            c => Between(c, "drinkablewater", "econfood"), _ => "econfood", 1),
        // 3a: Enhanced Shopping Economy vs NPC Purchasing Power, wages: NPC Purchasing Power's, as today.
        new("3a", "wages: NPC Purchasing Power's, as today", c => Between(c, "shoppingecon", "purchasingpower"), _ => "purchasingpower", 3),
        // 4c: Shops have more items vs the vendor-list fixes in this mod (the Unofficial Patches' removals and its Blackened Chainmail entry,
        // Crunk's Square Goggles): those entries go the compilation's way, the rest of Shops have more items applies.
        new("4c", "vendor list entry: the compilation's fix, the rest of Shops have more items applies",
            c => c.Versions.Count == 2 && c.Versions.Any(v => v.Source == "shopsmoreitems") && c.Versions.Any(v => v.Source is "upk" or "crunk"),
            c => c.Versions.First(v => v.Source != "shopsmoreitems").Source, 19),
        // 10a: NPCs Have Skeleton Repair Kits vs Shidan, Mercenary Captain's kits: 2, as today.
        new("10a", "Mercenary Captain's repair kits: NPCs Have Skeleton Repair Kits' 2, as today",
            c => Between(c, "skeletonkits", "shidan"), _ => "skeletonkits", 1),
        // 14a: General Balance Fixes vs Crunk, hive blood colour: each race its own colour (General Balance Fixes), as today.
        new("14a", "hive blood colour: General Balance Fixes' per-race colours, as today",
            c => Between(c, "generalbalance", "crunk") && c.Key.EndsWith("|field|int:blood colour", StringComparison.Ordinal), _ => "generalbalance", 6),
        // 15a: General Balance Fixes vs the Unofficial Patches, Torch Fire sound cutoff: General Balance Fixes' 10, as today.
        new("15a", "Torch Fire sound cutoff: General Balance Fixes' 10, as today", c => Between(c, "generalbalance", "upk"), _ => "generalbalance", 1),
        // N1 (found while building 0.2.0, not in the design report; decided as today): Prisoner Cages Now! removes the base research
        // 'Imprisonment' whose tech level Crunk lowers. Today the removal wins (Crunk's set finds the record gone and is skipped); so here.
        new("N1", "the research 'Imprisonment': Prisoner Cages Now! removes it, as today (Crunk's tech level change has nothing left to change)",
            c => Between(c, "prisonercages", "crunk") && c.Key == "2793-gamedata.base|record", _ => "prisonercages", 1),
        // 0.3.0: the decisions against the originals of these mods (1a, 5a, 8b, 17a), now inside the data.
        new("1a", "trade price: Economy and Food Rebalance's over Trade Routes Intensified's", c => Between(c, "econfood", "traderoutes"), _ => "econfood", 15),
        new("5a", "vendor list entry: Shops have more items' over Trade Routes Intensified's",
            c => Between(c, "shopsmoreitems", "traderoutes"), _ => "shopsmoreitems", 6),
        new("8b", "the Slaver Caravan Boss's backpack: Backpack Distribution's over Profitable Slavery's",
            c => Between(c, "profitableslavery", "backpacks"), _ => "backpacks", 1),
        new("17a", "Dried Fish: Pocket Change's over Food For Everyone's", c => Between(c, "pocketchange", "foodforeveryone"), _ => "pocketchange", 1),
        // 0.3.0 (the user, 2027-01-01): the waystation barman's first aid kit goes the Unofficial Patches' way.
        new("0.3.0", "the waystation barman's first aid kit: the Unofficial Patches'", c => Between(c, "upk", "foodforeveryone"), _ => "upk", 1),
    ];

    /// <summary>
    /// Whether <paramref name="c"/> is between exactly sources <paramref name="a"/> and <paramref name="b"/>.
    /// </summary>
    static bool Between(Conflict c, string a, string b) =>
        c.Versions.Count == 2 && c.Versions.Any(v => v.Source == a) && c.Versions.Any(v => v.Source == b);

    /// <summary>
    /// Decides the conflicts of <paramref name="file"/> that involve a small mod by <see cref="InternalRules"/> (each rule must match its count),
    /// and throws on any conflict a small mod is in that no rule decides.
    /// </summary>
    public static void Decide(ConflictFile file)
    {
        foreach (var rule in InternalRules)
        {
            var matched = file.Conflicts.Where(rule.Match).ToList();
            if (matched.Count != rule.Count)
                throw new InvalidOperationException($"decision {rule.Number}: {matched.Count} conflicts match, the design study found {rule.Count}: review");
            foreach (var c in matched)
            {
                c.Decision = rule.Winner(c);
                c.DecisionNote = $"User decision {rule.Number} (design report 2026-12-24): {rule.Why}.";
            }
            Console.WriteLine($"decision {rule.Number}: {matched.Count} conflicts -> {string.Join(", ", matched.Select(rule.Winner).Distinct())}");
        }

        var open = file.Conflicts.Where(c => c.Decision.Trim().Length == 0 && c.Versions.Any(v => ByKey.ContainsKey(v.Source))).ToList();
        if (open.Count > 0)
            throw new InvalidOperationException($"{open.Count} conflicts with a small mod have no decision, e.g. {open[0].Key} "
                + $"({string.Join(" vs ", open[0].Versions.Select(v => $"{v.Source} {v.Value}"))}): decide them in SmallMods.InternalRules");
    }

    #endregion

    #region Reading and building

    /// <summary>
    /// One small mod read: the mod, its .mod path (null when carried from the earlier data), and its statements (empty when carried).
    /// </summary>
    public sealed record Read(SmallMod Mod, string? Path, List<Statement> Statements);

    /// <summary>
    /// Whether <paramref name="e"/> adds one of Food For Everyone!'s two empty records ("CHARACTER", "ITEM", left by the editor; nothing names them).
    /// </summary>
    static bool IsBlank(Edit e) => e.Op == EditOps.AddRecord && e.RecordName is "CHARACTER" or "ITEM" && e.Record.EndsWith("Food4Everyone.mod", StringComparison.Ordinal);

    /// <summary>
    /// Reads every small mod the install holds; one not installed is carried from <paramref name="previous"/> later (throws when it has no
    /// earlier data either).
    /// </summary>
    public static List<Read> ReadAll(IReadOnlyDictionary<string, string> installed, IReadOnlyDictionary<string, DataFile> previous, GameDatabase db)
    {
        var result = new List<Read>();
        foreach (var mod in All)
        {
            if (!installed.TryGetValue(mod.Stem, out string? path))
            {
                if (!previous.ContainsKey(mod.Key))
                    throw new InvalidOperationException($"{mod.File} (Workshop {mod.WorkshopId}) is not installed and there is no data/{mod.Key}.json yet: "
                        + "subscribe to it so DataGen can read its .mod (nothing was written)");
                result.Add(new Read(mod, null, []));
                continue;
            }

            var statements = LeftOut.Filter(mod.Key, Statements.Read(mod.Key, FcsReader.ReadFile(path), db))
                .Where(s => mod.Take?.Invoke(s.Edit) != false && !IsBlank(s.Edit)).ToList();
            result.Add(new Read(mod, path, statements));
            Console.WriteLine($"{mod.Key} (#{mod.Number} {mod.Title}): {statements.Count} statements, {statements.Count(s => s.Changes)} changes");
        }
        return result;
    }

    /// <summary>
    /// Decision 11a: Splints' statements without its own 'Splint' AI task and its entries on the AI packages the Unofficial Patches already
    /// gives the identical task (by record and list), the rest pointed at the Unofficial Patches' task. Checks the two tasks match field for
    /// field and the entries' values match. <paramref name="upk"/> is the Unofficial Patches' statements; <paramref name="task"/> its task's id.
    /// </summary>
    public static List<Statement> Splints(List<Statement> splints, List<Statement> upk, out string task)
    {
        var ownTask = splints.Single(s => s.Edit.Op == EditOps.AddRecord && s.Edit.RecordType == "AiTask");
        var upkTask = upk.Single(s => s.Edit.Op == EditOps.AddRecord && s.Edit.RecordType == "AiTask" && s.Edit.RecordName == ownTask.Edit.RecordName);
        task = upkTask.Edit.Record;
        string Fields(Edit e) => string.Join(";", e.Content!.Fields.OrderBy(f => f.Field, StringComparer.Ordinal).Select(f => $"{f.FieldType}:{f.Field}={f.Value}"))
            + "|" + string.Join(";", e.Content.References.Select(r => $"{r.List}>{r.Target}"));
        if (Fields(ownTask.Edit) != Fields(upkTask.Edit))
            throw new InvalidOperationException($"Splints' task {ownTask.Edit.Record} differs from the Unofficial Patches' {task}: review decision 11a");

        string upkTaskId = task;
        var covered = upk.Where(s => s.Changes && s.Edit.Op == EditOps.Reference && s.Edit.Target == upkTaskId)
            .ToDictionary(s => (s.Edit.Record, s.Edit.List!), s => s.Edit.New);
        var kept = new List<Statement>();
        int dropped = 0;
        foreach (var s in splints)
        {
            if (s == ownTask) continue;
            if (s.Edit.Op != EditOps.Reference || s.Edit.Target != ownTask.Edit.Record)
                throw new InvalidOperationException($"Splints: unexpected statement {s.Key}: review decision 11a");

            if (covered.TryGetValue((s.Edit.Record, s.Edit.List!), out var theirs))
            {
                if (!RecordValues.Same(theirs, s.Edit.New))
                    throw new InvalidOperationException($"Splints: {s.Key} differs from the Unofficial Patches' entry: review decision 11a");
                dropped++;
                continue;
            }

            s.Edit.Target = upkTaskId;
            s.Edit.TargetName = upkTask.Edit.RecordName;
            kept.Add(new Statement(s.Source, s.Edit, s.Changes));
        }

        if (dropped != 24 || kept.Count != 12 || kept.Select(s => s.Edit.Record).Distinct().Count() != 6)
            throw new InvalidOperationException($"Splints: {dropped} entries the Unofficial Patches has, {kept.Count} kept on "
                + $"{kept.Select(s => s.Edit.Record).Distinct().Count()} packages; the design study found 24, 12 on 6: review decision 11a");
        Console.WriteLine($"splints (11a): its task and {dropped} entries the Unofficial Patches already makes left out; {kept.Count} entries on 6 "
            + $"packages pointed at {upkTaskId}");
        return kept;
    }

    /// <summary>
    /// The data file of one small mod: its changing statements as change sets (records joined by added or removed records together, split per
    /// record where possible), every set holding an edit whose file the game lacks left out (returned in <paramref name="dropped"/>), then the
    /// external rules applied. <paramref name="others"/> reads another installed mod's statements by file name (null when not installed).
    /// </summary>
    public static DataFile Build(Read read, GameDatabase db, string game, Func<string, List<Statement>?> others, Func<string, string> hash,
        out List<AssetUse> uses, out List<ChangeSet> dropped, List<string> notes)
    {
        var mod = read.Mod;
        var edits = read.Statements.Where(s => s.Changes).Select(s => s.Edit).ToList();
        foreach (var e in edits) e.Id = $"{mod.Key}:{EditKeys.Of(e)}";

        uses = Assets.Check(edits, game, Path.GetDirectoryName(read.Path!)!, db, mod.Stem);
        var missing = uses.Where(u => u.Missing).Select(u => u.Edit.Id).ToHashSet(StringComparer.Ordinal);
        var rule = new Rule(mod.Kind, mod.Title, $"{mod.Title}, merged whole.", "merged");
        ChangeSets.SplitHeadings.Add((mod.Key, mod.Title));
        var sets = ChangeSets.Build(mod.Key, edits, [mod.Title], (_, _) => rule, notes);
        dropped = sets.Where(c => c.Edits.Any(e => missing.Contains(e.Id))).ToList();
        sets = [.. sets.Except(dropped)];
        foreach (var set in sets) set.Description = Describe(mod, set);

        foreach (var x in ExternalRules.Where(r => r.Source == mod.Key)) Apply(x, mod, sets, others(x.OtherMod), notes);

        var ids = sets.GroupBy(c => c.Id).FirstOrDefault(g => g.Count() > 1);
        if (ids is not null) throw new InvalidOperationException($"change set id {ids.Key} is made twice");

        return new DataFile
        {
            Source = mod.Key,
            SourceName = mod.Title,
            SourceFile = mod.File,
            GeneratedFrom = $"{mod.File} (Workshop {mod.WorkshopId}, {hash(read.Path!)}) diffed against {string.Join(", ", db.Files)} by tools/DataGen"
                + (ExternalRules.Any(r => r.Source == mod.Key)
                    ? "; split and built-on edits against " + string.Join(", ", ExternalRules.Where(r => r.Source == mod.Key).Select(r => r.OtherMod).Distinct())
                    : ""),
            LeftOut =
            [
                .. LeftOutLines.TryGetValue(mod.Key, out string? line) ? [line] : Array.Empty<string>(),
                .. dropped.Count > 0
                    ? [$"{mod.Key}: {dropped.Count} change sets ({dropped.Sum(c => c.Edits.Count)} edits) that point record fields at files only its own folder holds (left-out-assets.md)."]
                    : Array.Empty<string>(),
            ],
            ChangeSets = sets,
        };
    }

    /// <summary>
    /// A set's description: the mod and author, the records it changes (no values), and what happens with the original still enabled.
    /// </summary>
    static string Describe(SmallMod mod, ChangeSet set)
    {
        var records = set.Edits.GroupBy(e => e.Record).Select(g => $"{g.First().RecordType} '{g.First().RecordName.Trim()}' ({Count(g.Count(), "change")}"
            + (g.Any(e => e.Op == EditOps.AddRecord) ? ", added" : g.Any(e => e.Op == EditOps.RemoveRecord) ? ", removed" : "") + ")").ToList();
        string what = records.Count <= 4 ? string.Join(", ", records) : $"{string.Join(", ", records.Take(3))} and {records.Count - 3} more records";
        return $"{mod.Credit} (Workshop {mod.WorkshopId}), merged whole: {what}. Same values as that mod, so with {mod.File} still enabled this set "
            + "counts as already present.";
    }

    /// <summary>
    /// "1 change" / "2 changes".
    /// </summary>
    static string Count(int n, string word) => $"{n} {word}{(n == 1 ? "" : "s")}";

    /// <summary>
    /// Applies one external rule: finds the keys where <paramref name="other"/> (the other mod's statements) says something else than this
    /// mod's changing edits, checks their count, and builds each edit on the other mod's value or moves it into a set of its own.
    /// </summary>
    static void Apply(ExternalRule rule, SmallMod mod, List<ChangeSet> sets, List<Statement>? other, List<string> notes)
    {
        if (other is null) throw new InvalidOperationException($"decision {rule.Number}: {rule.OtherMod} is not installed, so its values cannot be read: install it or keep the earlier data");

        var theirs = other.GroupBy(s => s.Key).ToDictionary(g => g.Key, g => g.Last(), StringComparer.Ordinal);
        var hits = sets.SelectMany(s => s.Edits.Select(e => (Set: s, Edit: e)))
            .Where(x => theirs.TryGetValue(EditKeys.Of(x.Edit), out var t) && !RecordValues.Same(t.Edit.New, x.Edit.New))
            .ToList();
        if (hits.Count != rule.Keys)
            throw new InvalidOperationException($"decision {rule.Number}: {mod.Key} and {rule.OtherMod} disagree on {hits.Count} keys, the design study "
                + $"found {rule.Keys}: review ({string.Join("; ", hits.Take(5).Select(h => EditKeys.Of(h.Edit)))})");

        var original = sets.ToDictionary(s => s.Id, s => s.Edits.ToList(), StringComparer.Ordinal);
        foreach (var (set, edit) in hits)
        {
            var their = theirs[EditKeys.Of(edit)].Edit.New;
            if (rule.Mode == ExternalMode.BuildsOn)
            {
                edit.BuildsOn = [new BuildsOn { Mod = rule.OtherMod, Expected = their, New = edit.New }];
                continue;
            }

            if (original[set.Id].Count == 1)
            {
                set.Description += $" (Decision {rule.Number}: {rule.Why}.)";
                continue;
            }

            int index = original[set.Id].IndexOf(edit);
            set.Edits.Remove(edit);
            var added = sets.SelectMany(s => s.Edits.Where(e => e.Op == EditOps.AddRecord).Select(e => (e.Record, s.Id)))
                .ToDictionary(x => x.Record, x => x.Id, StringComparer.Ordinal);
            var requires = new SortedSet<string>(set.Requires ?? [], StringComparer.Ordinal);
            foreach (string target in Targets(edit)) if (added.TryGetValue(target, out string? id)) requires.Add(id);
            var own = new ChangeSet
            {
                Id = $"{set.Id}/split-{index}",
                Source = set.Source,
                Kind = set.Kind,
                Category = set.Category,
                Description = $"{mod.Credit}: {edit.RecordType} '{edit.RecordName.Trim()}' {Effects.FieldText(edit)} on its own (decision {rule.Number}: "
                    + $"{rule.Why}). While {rule.OtherMod} is loaded only this set is skipped; the rest of the record's changes still apply.",
                Edits = [edit],
                Requires = requires.Count == 0 ? null : [.. requires],
            };
            sets.Insert(sets.IndexOf(set) + 1, own);
        }

        var built = hits.Count(h => h.Edit.BuildsOn is not null);
        notes.Add($"decision {rule.Number}: {mod.Key} vs {rule.OtherMod}: {hits.Count} keys {(rule.Mode == ExternalMode.BuildsOn ? $"built on its value ({built})" : "split into sets of their own")}");
        Console.WriteLine($"  decision {rule.Number}: {mod.Key} vs {rule.OtherMod}: {hits.Count} keys, {rule.Mode}");
    }

    /// <summary>
    /// The records an edit names: its reference target, or an added record's reference targets.
    /// </summary>
    static IEnumerable<string> Targets(Edit e)
    {
        if (e.Target is { } target) yield return target;
        foreach (var r in e.Content?.References ?? []) yield return r.Target;
    }

    /// <summary>
    /// Throws when a small mod's change edits a key a storage source's data edits to another value (those sources are checked apart from the
    /// conflict file).
    /// </summary>
    public static void CheckAgainst(IEnumerable<DataFile> small, IEnumerable<ChangeSet> storage)
    {
        var theirs = storage.SelectMany(c => c.Edits).GroupBy(EditKeys.Of).ToDictionary(g => g.Key, g => g.First(), StringComparer.Ordinal);
        foreach (var e in small.SelectMany(f => f.ChangeSets).SelectMany(c => c.Edits))
        {
            if (theirs.TryGetValue(EditKeys.Of(e), out var t) && !RecordValues.Same(t.New, e.New))
                throw new InvalidOperationException($"{e.Id} edits what {t.Id} edits, to another value: decide the conflict first");
        }
    }

    #endregion
}
