using KenshiPatchesAndFixesMeitou.Model;

namespace KenshiPatchesAndFixesMeitou.Settings;

/// <summary>
/// 0.2.2: the kind of each small mod merged whole (the "Small mods" group: the four of 0.1.0 and the 29 of 0.2.0), by source toggle key and data
/// source. Every set of such a mod takes this kind when the data loads (<see cref="Apply"/>), so the kind toggles, the presets
/// (<see cref="Presets"/>: a small mod's row is on in a preset that keeps its kind) and the troubleshooting helper all read the same kind. Fix:
/// repairs something wrong or broken; quality of life: convenience, no change to game balance; balance: changes numbers, prices, strength,
/// spawns, AI difficulty or the economy. Where unsure, balance. Four differ from what their data file says (written by DataGen in 0.2.0); the
/// data files are not regenerated for this, so this table wins: Complex AI - Anti-Assassinate (fix: NPCs react to assassination attempts, an AI
/// difficulty change), Trade While Disguised (quality of life: shops trade with a disguised player, access the game withholds), Prisoner Cages
/// Now! (quality of life: removes the Imprisonment research, a progression change) and Drinkable Water (quality of life: water jug and water
/// charges, stacking and use, a survival number) are balance.
/// </summary>
public static class SmallModKinds
{
    /// <summary>
    /// Each small mod: its source toggle's key, its data source and its kind, in the page's order (fixes, quality of life, balance; alphabetical
    /// by label within each).
    /// </summary>
    public static readonly (string Key, string Source, string Kind)[] All =
    [
        (nameof(PatchSettings.CoastZones), "coastzones", Kinds.Fix),
        (nameof(PatchSettings.FarmStorage), "farmstorage", Kinds.Fix),
        (nameof(PatchSettings.NobleHunterShoes), "nobleshoes", Kinds.Fix),
        (nameof(PatchSettings.SplintKits), "splints", Kinds.Fix),
        (nameof(PatchSettings.GorilloFur), "gorillofur", Kinds.Fix),
        (nameof(PatchSettings.LetsTalk), "letstalk", Kinds.Qol),
        (nameof(PatchSettings.VanillaArmorColors), "armorcolors", Kinds.Qol),
        (nameof(PatchSettings.StrongerGates), "strongergates", Kinds.Balance),
        (nameof(PatchSettings.BackpackDistribution), "backpacks", Kinds.Balance),
        (nameof(PatchSettings.HardLaborStrength), "hardlabor", Kinds.Balance), // 0.2.3: "Bigger mine storage", so it sorts here
        (nameof(PatchSettings.AntiAssassinate), "antiassassinate", Kinds.Balance),
        (nameof(PatchSettings.AntiSneak), "antisneak", Kinds.Balance),
        (nameof(PatchSettings.CheaperCopper), "cheapcopper", Kinds.Balance),
        (nameof(PatchSettings.FunCrossbows), "funcrossbows", Kinds.Balance),
        (nameof(PatchSettings.CubicCubes), "cubiccubes", Kinds.Balance),
        (nameof(PatchSettings.DrinkableWater), "drinkablewater", Kinds.Balance),
        (nameof(PatchSettings.EconomyFoodRebalance), "econfood", Kinds.Balance),
        (nameof(PatchSettings.ShoppingEconomy), "shoppingecon", Kinds.Balance),
        (nameof(PatchSettings.FoodForEveryone), "foodforeveryone", Kinds.Balance),
        (nameof(PatchSettings.ForgivingToughness), "forgivingtoughness", Kinds.Balance),
        (nameof(PatchSettings.GeneralBalanceFixes), "generalbalance", Kinds.Balance),
        (nameof(PatchSettings.MilitaryCrossbowmen), "crossbowmen", Kinds.Balance),
        (nameof(PatchSettings.MoreSkeletons), "moreskeletons", Kinds.Balance),
        (nameof(PatchSettings.NobleHunterSquads), "noblesquads", Kinds.Balance),
        (nameof(PatchSettings.PurchasingPower), "purchasingpower", Kinds.Balance),
        (nameof(PatchSettings.SkeletonRepairKits), "skeletonkits", Kinds.Balance),
        (nameof(PatchSettings.PlateJacketsEqual), "platejackets", Kinds.Balance),
        (nameof(PatchSettings.PocketChange), "pocketchange", Kinds.Balance),
        (nameof(PatchSettings.PrisonerCages), "prisonercages", Kinds.Balance),
        (nameof(PatchSettings.ProfitableSlavery), "profitableslavery", Kinds.Balance),
        (nameof(PatchSettings.SensibleSlavers), "sensibleslavers", Kinds.Balance),
        (nameof(PatchSettings.UsefulShoes), "usefulshoes", Kinds.Balance),
        (nameof(PatchSettings.ShopsMoreItems), "shopsmoreitems", Kinds.Balance),
        (nameof(PatchSettings.StorageDoubled), "storagedoubled", Kinds.Balance),
        (nameof(PatchSettings.StrongerUniqueRecruits), "uniquerecruits", Kinds.Balance),
        (nameof(PatchSettings.TradeRoutes), "traderoutes", Kinds.Balance),
        (nameof(PatchSettings.TradeWhileDisguised), "tradedisguised", Kinds.Balance),
        (nameof(PatchSettings.TrainingDummy), "trainingdummy", Kinds.Balance),
        (nameof(PatchSettings.ViableHiveSoldiers), "hivesoldiers", Kinds.Balance),
        (nameof(PatchSettings.WeakEnemySquads), "weakenemies", Kinds.Balance),
    ];

    /// <summary>
    /// The small mods' source toggle keys.
    /// </summary>
    public static readonly IReadOnlyList<string> Keys = [.. All.Select(m => m.Key)];

    /// <summary>
    /// The kind of each small mod, by data source.
    /// </summary>
    static readonly Dictionary<string, string> BySource = All.ToDictionary(m => m.Source, m => m.Kind, StringComparer.Ordinal);

    /// <summary>
    /// Gives every set of a small mod in <paramref name="files"/> that mod's kind; returns how many sets changed kind.
    /// </summary>
    public static int Apply(IEnumerable<DataFile> files)
    {
        int changed = 0;
        foreach (var file in files)
        {
            if (!BySource.TryGetValue(file.Source, out string? kind)) continue;
            foreach (var set in file.ChangeSets.Where(s => s.Kind != kind))
            {
                set.Kind = kind;
                changed++;
            }
        }
        return changed;
    }
}
