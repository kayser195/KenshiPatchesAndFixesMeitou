using KenshiPatchesAndFixesMeitou.Settings;
using Meitou.Modding;

namespace KenshiPatchesAndFixesMeitou.Ui;

/// <summary>
/// Finds the mods this one merges in the loaded files (<c>GameDatabase.Files</c>: a mod by its <c>mods.cfg</c> name, <c>&lt;stem&gt;.mod</c>). Their
/// record changes are merged before this mod's pass, so the pass finds its edits already present or changed and skips them; the player is told
/// to disable them: a warning in the log, the Mods page's Warning row and a notice each time a world is entered. The three source mods
/// (<see cref="Files"/>) are warned about whenever loaded (the race rules also stand aside then); the small mods taken in whole
/// (<see cref="Merged"/>) only while their source and heading toggles are on, as only then does this mod make their changes.
/// </summary>
public sealed class OriginalMods
{
    /// <summary>
    /// The three source mods' file names.
    /// </summary>
    public static readonly string[] Files = ["Unofficial Patches for Kenshi.mod", "Shidan's Tweaks & Fixes.mod", "CrunkTweakCompilation.mod"];

    /// <summary>
    /// The small mods taken in whole: file name, and the source and heading toggles under which this mod makes their changes (the 0.2.0 small
    /// mods have a source toggle only). Not Hard labor uses strength.mod (0.2.3): this mod carries only its storage, on the base game's jobs, so
    /// that mod still makes its own Strength jobs and may stay enabled.
    /// </summary>
    public static readonly (string File, string Source, string? Heading)[] Merged =
    [
        ("Fixed Farm Storage.mod", nameof(PatchSettings.FarmStorage), nameof(PatchSettings.FarmStorageSizes)),
        ("Storage Amount Doubled.mod", nameof(PatchSettings.StorageDoubled), nameof(PatchSettings.StorageAmountDoubled)),
        ("cubic cubes.mod", nameof(PatchSettings.CubicCubes), nameof(PatchSettings.FoodcubeSize)),
        ("Training_Dummy_Tweak_@Kotegiri.mod", nameof(PatchSettings.TrainingDummy), nameof(PatchSettings.TrainingDummyLevels)),
        ("General Balance Fixes.mod", nameof(PatchSettings.GeneralBalanceFixes), null),
        ("WeakEnemiesSquads.mod", nameof(PatchSettings.WeakEnemySquads), null),
        ("Viable Hive Soldier Drone.mod", nameof(PatchSettings.ViableHiveSoldiers), null),
        ("Vanilla Armor Colors.mod", nameof(PatchSettings.VanillaArmorColors), null),
        ("Military Crossbowmen.mod", nameof(PatchSettings.MilitaryCrossbowmen), null),
        ("forgivingtoughness.mod", nameof(PatchSettings.ForgivingToughness), null),
        ("Trade While Disguised.mod", nameof(PatchSettings.TradeWhileDisguised), null),
        ("Stronger Unique Recruits.mod", nameof(PatchSettings.StrongerUniqueRecruits), null),
        ("defensivegates.mod", nameof(PatchSettings.StrongerGates), null),
        ("Splints.mod", nameof(PatchSettings.SplintKits), null),
        ("SlightlyHarderKenshi-Copper50.mod", nameof(PatchSettings.CheaperCopper), null),
        ("Sensible Slavers.mod", nameof(PatchSettings.SensibleSlavers), null),
        ("Prisoner Cage Now!.mod", nameof(PatchSettings.PrisonerCages), null),
        ("Plate Jackers are Equal.mod", nameof(PatchSettings.PlateJacketsEqual), null),
        ("More skeletons in bars.mod", nameof(PatchSettings.MoreSkeletons), null),
        ("CAI Anti-Sneak.mod", nameof(PatchSettings.AntiSneak), null),
        ("CAI Anti-Assassinate.mod", nameof(PatchSettings.AntiAssassinate), null),
        ("Crossbows are more interesting.mod", nameof(PatchSettings.FunCrossbows), null),
        ("Drinkable Water.mod", nameof(PatchSettings.DrinkableWater), null),
        ("shoes become useful.mod", nameof(PatchSettings.UsefulShoes), null),
        ("shoppingecon.mod", nameof(PatchSettings.ShoppingEconomy), null),
        ("NPCPurchasingPower.mod", nameof(PatchSettings.PurchasingPower), null),
        ("Economy and Food Rebalance with More Regional Pricing.mod", nameof(PatchSettings.EconomyFoodRebalance), null),
        ("Shops have more items(Lite).mod", nameof(PatchSettings.ShopsMoreItems), null),
        ("Pocket Change 3.0.mod", nameof(PatchSettings.PocketChange), null),
        ("NPCs Have Skeleton Repair Kits.mod", nameof(PatchSettings.SkeletonRepairKits), null),
        ("Let's Talk.mod", nameof(PatchSettings.LetsTalk), null),
        ("Profitable Slavery.mod", nameof(PatchSettings.ProfitableSlavery), null),
        ("Noble Hunter wear Footwear now.mod", nameof(PatchSettings.NobleHunterShoes), null),
        ("Trade Prices.mod", nameof(PatchSettings.TradeRoutes), null),
        ("Food4Everyone.mod", nameof(PatchSettings.FoodForEveryone), null),
        ("Backpack Distribution.mod", nameof(PatchSettings.BackpackDistribution), null),
        ("monkefurfix.mod", nameof(PatchSettings.GorilloFur), null),
        ("Accurate Zones Patch.mod", nameof(PatchSettings.CoastZones), null),
    ];

    /// <summary>
    /// What a merged mod's warning adds when this mod's values differ from the original's: removing the original then changes the game.
    /// </summary>
    public static readonly IReadOnlyDictionary<string, string> Differs = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    {
        ["Training_Dummy_Tweak_@Kotegiri.mod"] = "Training_Dummy_Tweak_@Kotegiri.mod's caps differ from this mod's: while it is enabled its "
            + "Training Dummy MkII and MkIII keep that mod's caps; without it they are 25 / 35 (Max Skill Level 24 / 34), like every other trainer.",
        // Decision 4c: 19 vendor entries go the compilations' way.
        ["Shops have more items(Lite).mod"] = "Without Shops have more items, 19 vendor entries it changes keep the Unofficial Patches' and Crunk's fixes.",
        // Decision 8b: the one deliberate change from today.
        ["Profitable Slavery.mod"] = "Without Profitable Slavery, the Slaver Caravan Boss keeps Backpack Distribution's backpack.",
    };

    /// <summary>
    /// The longest notice the Mods page's Warning row holds.
    /// </summary>
    public const int MaxNotice = 1024;

    /// <summary>
    /// The notice for the warned mods, or null when there are none.
    /// </summary>
    readonly string? _notice;

    /// <summary>
    /// Whether the notice was shown since the title screen was last open.
    /// </summary>
    bool _shown;

    /// <summary>
    /// The mods of <paramref name="loaded"/> to warn about under <paramref name="settings"/> (<see cref="Warned"/>).
    /// </summary>
    public OriginalMods(IEnumerable<string> loaded, PatchSettings settings)
    {
        var found = Warned([.. loaded], settings);
        if (found.Count > 0) _notice = "Kenshi Patches and Fixes Meitou: " + Notice(found);
    }

    /// <summary>
    /// The three source mods among <paramref name="loaded"/> (the race rules stand aside while one is loaded).
    /// </summary>
    public static List<string> Loaded(IEnumerable<string> loaded) => [.. Files.Where(o => loaded.Contains(o, StringComparer.OrdinalIgnoreCase))];

    /// <summary>
    /// The mods of <paramref name="loaded"/> to warn about: the source mods, and each merged mod whose source and heading toggles are on in
    /// <paramref name="settings"/>.
    /// </summary>
    public static List<string> Warned(IReadOnlyCollection<string> loaded, PatchSettings settings) =>
    [
        .. Loaded(loaded),
        .. Merged.Where(m => loaded.Contains(m.File, StringComparer.OrdinalIgnoreCase) && settings.Get(m.Source) && (m.Heading is null || settings.Get(m.Heading)))
            .Select(m => m.File),
    ];

    /// <summary>
    /// What the player is told about the mods <paramref name="found"/> (the notice, and the Mods page's Warning row).
    /// </summary>
    public static string Notice(IReadOnlyCollection<string> found)
    {
        if (found.Count == 0) return "";

        // Up to three by " and " as before; more (0.2.0: up to 33) by commas, cut to the Warning row's length with the rest counted (the log
        // names each one).
        string Text(IReadOnlyList<string> names, int more) =>
            "disable " + (more == 0 && names.Count <= 3 ? string.Join(" and ", names) : string.Join(", ", names) + (more > 0 ? $" and {more} more (see the log)" : ""))
            + " in the launcher to avoid conflicts (this mod already makes their changes)."
            + string.Concat(names.Where(Differs.ContainsKey).Select(f => " " + Differs[f]));

        var all = found.ToList();
        for (int n = all.Count; n > 0; n--)
        {
            string text = Text(all.Take(n).ToList(), all.Count - n);
            if (text.Length <= MaxNotice - 40) return text;
        }
        return Text([], all.Count);
    }

    /// <summary>
    /// The log warning for one loaded mod this one merges.
    /// </summary>
    public static string Warning(string file) =>
        $"WARNING: the original {file} is enabled too. Its record changes are merged before this mod's, which then skips them; disable it in the launcher."
        + (Differs.TryGetValue(file, out string? differs) ? " " + differs : "");

    /// <summary>
    /// Once a frame: shows the notice on the first frame of each world.
    /// </summary>
    public void Frame(ModFrame frame)
    {
        if (_notice is null) return;

        if (frame.TitleOpen)
        {
            _shown = false;
            return;
        }

        if (_shown) return;

        _shown = true;
        frame.Notify(_notice, error: true);
    }
}
