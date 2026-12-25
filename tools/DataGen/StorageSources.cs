using KenshiPatchesAndFixesMeitou.Model;
using Meitou.Data;

namespace DataGen;

/// <summary>
/// Two storage mods taken in whole, each as a source of its own (<c>data/farmstorage.json</c>, <c>data/storagedoubled.json</c>), generated from
/// the .mod in the Workshop folder diffed against the base game (<see cref="MeitouSource.WholeMod(string, string, IReadOnlyList{Statement}, string, string, Func{string, bool}, Func{string, List{Edit}, string}, string, out int)"/>):
/// <list type="bullet">
/// <item>Fixed Farm Storage (Workshop 3089486645, by Swifvente): the six farms' output storage (<c>produces</c>), heading "Farm storage sizes",
/// fixes.</item>
/// <item>Storage Amount Doubled (Workshop 1602889027, by "Ever"): the doubled <c>stackable bonus mult</c> of 64 storage buildings, heading
/// "Storage amount doubled", balance; its 28 removals of instances the base game lacks change nothing and are dropped. Under the same heading,
/// in sets of their own (<see cref="OnForgottenBuildings"/>), the storage buildings Forgotten Buildings changes and Storage Amount Doubled does
/// not, doubled on top of Forgotten Buildings' value (<see cref="Edit.BuildsOn"/>).</item>
/// </list>
/// </summary>
static class StorageSources
{
    public const string FarmKey = "farmstorage";
    public const string FarmName = "Fixed Farm Storage";
    public const string FarmHeading = "Farm storage sizes";

    public const string DoubledKey = "storagedoubled";
    public const string DoubledName = "Storage Amount Doubled";
    public const string DoubledHeading = "Storage amount doubled";

    /// <summary>
    /// The mod whose storage values the extra sets build on.
    /// </summary>
    public const string Forgotten = "Forgotten Buildings";

    /// <summary>
    /// The field both mods double.
    /// </summary>
    const string Stack = "stackable bonus mult";

    /// <summary>
    /// Fixed Farm Storage's sets: the produces entries of its six farms.
    /// </summary>
    public static List<ChangeSet> Farm(IReadOnlyList<Statement> statements)
    {
        var sets = MeitouSource.WholeMod(FarmKey, FarmName + ".mod", statements, FarmHeading, Kinds.Fix,
            t => t == "BuildingFunctionality|ref:produces",
            (farm, edits) => $"{farm}: {string.Join("; ", edits.Select(Produce))}. The farm's output storage holds what the largest farm of "
                + "this crop yields, so workers no longer walk back and forth because it fills before the harvest is done (the game has one value "
                + "for every farm size). From Fixed Farm Storage (Workshop 3089486645, by Swifvente); same values as that mod, so with it still "
                + "enabled the set counts as already present.",
            "fixed-farm-storage");
        if (sets.Count != 6 || sets.Sum(s => s.Edits.Count) != 6)
            throw new InvalidOperationException($"{FarmName}: {sets.Count} sets, expected its 6 farms: review the new version");
        return sets;

        static string Produce(Edit e) =>
            $"its {e.TargetName ?? e.Target} output storage {string.Join(" ", e.Expected.Values!)} -> {string.Join(" ", e.New.Values!)}"
            + (e.Expected.Values![1] != e.New.Values![1] ? $" (the second number, {e.Expected.Values[1]} -> {e.New.Values[1]}, is not read by the game for an output)" : "");
    }

    /// <summary>
    /// Storage Amount Doubled's sets: its doubled stack multipliers, no-op instance removals dropped (<paramref name="dropped"/>).
    /// </summary>
    public static List<ChangeSet> Doubled(IReadOnlyList<Statement> statements, out int dropped)
    {
        var sets = MeitouSource.WholeMod(DoubledKey, DoubledName + ".mod", statements, DoubledHeading, Kinds.Balance,
            t => t == "Building|" + Stack,
            (building, edits) => $"{building}: stacks inside are {Text(edits[0].New)} times as large as in a character's inventory (was "
                + $"{Text(edits[0].Expected)}), double the base game's. From Storage Amount Doubled (Workshop 1602889027, by \"Ever\"); same value as "
                + "that mod, so with it still enabled the set counts as already present.",
            "storage-amount-doubled", out dropped);
        // The removals of instances the base game lacks: the reader already marks them as changing nothing.
        dropped += statements.Count(x => !x.Changes && x.Edit.Op == EditOps.Instance && x.Edit.New.State == States.Removed);
        if (dropped != 28) throw new InvalidOperationException($"{DoubledName}: {dropped} instance removals that change nothing, expected 28: review");
        var notDouble = sets.SelectMany(s => s.Edits).Where(e => Number(e.New) != 2 * Number(e.Expected)).ToList();
        if (sets.Count != 64 || notDouble.Count > 0)
            throw new InvalidOperationException($"{DoubledName}: {sets.Count} sets, {notDouble.Count} not doubling the base value: review the new version");
        return sets;
    }

    /// <summary>
    /// The storage buildings whose <c>stackable bonus mult</c> Forgotten Buildings (<paramref name="forgotten"/>) changes and Storage Amount
    /// Doubled (<paramref name="doubled"/>, its records) does not, doubled: one set each, under the same heading, labelled apart. The edit
    /// expects the base game's value and writes double it; it also builds on Forgotten Buildings' value, writing double that
    /// (<see cref="Edit.BuildsOn"/>), so with Forgotten Buildings enabled its change is kept and doubled. Both values are fixed here: any other
    /// value (another mod's, or a later version of Forgotten Buildings) skips the set as for any edit.
    /// </summary>
    public static List<ChangeSet> OnForgottenBuildings(IReadOnlyList<Statement> forgotten, IReadOnlySet<string> doubled, GameDatabase db)
    {
        var sets = new List<ChangeSet>();
        foreach (var s in forgotten.Where(x => x.Changes && x.Edit.Op == EditOps.Field && x.Edit.Field == Stack && !doubled.Contains(x.Edit.Record))
                     .OrderBy(x => x.Edit.Record, StringComparer.Ordinal))
        {
            var fb = s.Edit;
            if (db.Find(fb.Record) is null) throw new InvalidOperationException($"{Forgotten}: {fb.Record} is not a base game record");

            float baseValue = Number(fb.Expected), theirs = Number(fb.New);
            var edit = new Edit
            {
                Op = EditOps.Field,
                Record = fb.Record,
                RecordName = fb.RecordName,
                RecordType = fb.RecordType,
                FieldType = FieldTypes.Float,
                Field = Stack,
                Expected = Value(baseValue),
                New = Value(2 * baseValue),
                BuildsOn = [new BuildsOn { Mod = Forgotten + ".mod", Expected = Value(theirs), New = Value(2 * theirs) }],
            };
            string name = fb.RecordName.Trim();
            sets.Add(new ChangeSet
            {
                Id = $"{DoubledKey}/{ChangeSets.Slug(DoubledHeading)}/{fb.Record}/on-forgotten-buildings",
                Source = DoubledKey,
                Kind = Kinds.Balance,
                Category = DoubledHeading,
                Description = $"{name}: stack multiplier doubled as Storage Amount Doubled doubles the others (it does not list this building). "
                    + $"With Forgotten Buildings enabled, which sets it to {Format(theirs)}, it becomes {Format(2 * theirs)}: that mod's change is "
                    + $"kept and doubled. Without it, the base game's {Format(baseValue)} becomes {Format(2 * baseValue)}. Any other value (another "
                    + "mod's) skips the set. Not in Storage Amount Doubled itself: added by this mod at your request.",
                Edits = [edit],
            });
        }

        string[] names = [.. sets.Select(x => x.Edits[0].RecordName.Trim())];
        string[] expected = ["Large Barrels", "Wooden Barrel", "Cannibal Storage", "Storage: Stones (old)"];
        if (!names.Order().SequenceEqual(expected.Order()))
            throw new InvalidOperationException($"{Forgotten}: the buildings it changes outside Storage Amount Doubled are {string.Join(", ", names)}, "
                + $"expected {string.Join(", ", expected)}: review");
        return sets;
    }

    public const string CubicKey = "cubiccubes";
    public const string CubicName = "Foodcubes³ (Cubic Cubes)";
    public const string CubicMod = "cubic cubes";
    public const string CubicHeading = "Foodcube size";

    /// <summary>
    /// Cubic Cubes ("Foodcubes³", Workshop 1660366171, by Nernbutt): the Foodcube's inventory footprint width 3 -> 2 (a 2x2 cube), heading
    /// "Foodcube size", balance. Its icon edit points at a picture only its own folder holds (<paramref name="missing"/>, from
    /// <see cref="Assets.Check"/>): that edit alone is left out (<paramref name="dropped"/>, a set of its own for left-out-assets.md), so the cube
    /// keeps its base-game picture.
    /// </summary>
    public static List<ChangeSet> Cubic(IReadOnlyList<Statement> statements, IReadOnlySet<string> missing, out List<ChangeSet> dropped)
    {
        var kept = statements.Where(x => !missing.Contains(x.Edit.Id)).ToList();
        var left = statements.Where(x => x.Changes && missing.Contains(x.Edit.Id)).ToList();
        var sets = MeitouSource.WholeMod(CubicKey, CubicMod + ".mod", kept, CubicHeading, Kinds.Balance,
            t => t == "Item|inventory footprint width",
            (item, edits) => $"{item}: {string.Join(", ", edits.Select(e => $"{e.Field} {Text(e.Expected)} -> {Text(e.New)}"))}, so it takes 2x2 "
                + "slots instead of 3x2. From Cubic Cubes (Workshop \"Foodcubes³\" 1660366171, by Nernbutt); same value as that mod, so with it "
                + "still enabled the set counts as already present. Its square picture comes from this mod's own copy (the next set).",
            "cubic-cubes");
        if (sets.Count != 1 || sets[0].Edits.Count != 1 || left.Count != 1)
            throw new InvalidOperationException($"{CubicMod}: {sets.Count} sets, {left.Count} file edits; expected the Foodcube's width and its icon: review");

        dropped =
        [
            new ChangeSet
            {
                Id = $"{CubicKey}/{ChangeSets.Slug(CubicHeading)}/{left[0].Edit.Record}/icon",
                Source = CubicKey,
                Kind = Kinds.Balance,
                Category = CubicHeading,
                Description = $"{left[0].Edit.RecordName.Trim()}: its icon set to Cubic Cubes' square picture, a file only that mod's folder holds. "
                    + "Left out alone (the width is kept in its own set), so the cube keeps the base game's picture.",
                Edits = [.. left.Select(x => x.Edit)],
            },
        ];
        return sets;
    }

    /// <summary>
    /// Decision D4(a): the Foodcube's icon pointed at this mod's own 2x2 picture (<see cref="FoodcubeIcon"/>, cut from the game's
    /// Foodcube.png like Cubic Cubes' own), a set of its own right after <paramref name="width"/>, which it requires (a square picture on a 3x2
    /// cube would look stretched). Same kind and heading as the width, so the presets and toggles keep them together. Left out while Cubic
    /// Cubes is loaded: that mod points the icon at its own copy of the same picture.
    /// </summary>
    public static ChangeSet CubicIcon(Edit theirs, ChangeSet width) => new()
    {
        Id = $"{CubicKey}/{ChangeSets.Slug(CubicHeading)}/{theirs.Record}/icon",
        Source = CubicKey,
        Kind = Kinds.Balance,
        Category = CubicHeading,
        Description = $"{theirs.RecordName.Trim()}: its icon set to a 2x2 picture to match its 2x2 size: this mod's own icons/{FoodcubeIcon.FileName}, "
            + "cut from the game's own Foodcube picture (the same picture Cubic Cubes shows; that mod's file is not shipped). Needs the width "
            + "set; left out while cubic cubes.mod is loaded, which shows its own copy of the same picture.",
        Edits =
        [
            new Edit
            {
                Op = theirs.Op,
                Record = theirs.Record,
                RecordName = theirs.RecordName,
                RecordType = theirs.RecordType,
                FieldType = theirs.FieldType,
                Field = theirs.Field,
                Expected = theirs.Expected,
                New = RecordValues.Of(FoodcubeIcon.FieldValue),
            },
        ],
        Requires = [width.Id],
        ProvidedBy = [CubicMod + ".mod"],
    };

    public const string DummyKey = "trainingdummy";
    public const string DummyName = "Training Dummy (Attack Stat) Tweak";
    public const string DummyMod = "Training_Dummy_Tweak_@Kotegiri";
    public const string DummyHeading = "Training dummy levels";

    /// <summary>
    /// Training Dummy (Attack Stat) Tweak (Workshop 807715809, by Kotegiri): the three melee training dummies' <c>output rate</c>, their skill cap,
    /// heading "Training dummy levels", balance. The records and field are taken from the mod (which raises the base game's 6 / 11 / 16, checked
    /// here), the values are this mod's tier caps (<see cref="TierCaps"/>: 15 / 25 / 35, the panel's Max Skill Level one less: 14 / 24 / 34), the
    /// same as every other trainer's. So with the mod enabled MkI counts as already present and MkII and MkIII are skipped as changed (its 30 /
    /// 45 stay). Its records also list empty reference lists, which add nothing, and spell the names "mkI": they are not marked renamed, so the
    /// game keeps its own names and no rename edit comes of them.
    /// </summary>
    public static List<ChangeSet> Dummy(IReadOnlyList<Statement> statements)
    {
        var sets = MeitouSource.WholeMod(DummyKey, DummyMod + ".mod", statements, DummyHeading, Kinds.Balance,
            t => t == "Building|output rate",
            (dummy, edits) => "", "training-dummy-tweak");
        var values = sets.SelectMany(s => s.Edits).OrderBy(e => Number(e.Expected)).Select(e => (Number(e.Expected), Number(e.New))).ToArray();
        float[] bases = [6, 11, 16];
        if (sets.Count != 3 || !values.Select(v => v.Item1).SequenceEqual(bases) || values.Any(v => v.Item2 <= v.Item1))
            throw new InvalidOperationException($"{DummyMod}: {sets.Count} sets ({string.Join(", ", values)}), expected the three melee dummies "
                + "(base game caps 6/11/16), each raised: review the new version");

        // This mod's caps by tier, in place of the mod's own values (its records and field are kept).
        string[] tiers = ["I", "II", "III"];
        var ordered = sets.OrderBy(s => Number(s.Edits[0].Expected)).ToList();
        for (int i = 0; i < 3; i++)
        {
            var edit = ordered[i].Edits[0];
            float before = Number(edit.Expected), theirs = Number(edit.New), after = TierCaps[i];
            if (after <= before) throw new InvalidOperationException($"{DummyMod}: tier {tiers[i]} cap {after} would not raise the base game's {before}");

            edit.New = Value(after);
            ordered[i].Description = $"{edit.RecordName.Trim()} (trains Melee Attack, tier {tiers[i]}): skill cap (output rate) {Format(before)} -> "
                + $"{Format(after)}, so its Max Skill Level is {Format(after - 1)} instead of {Format(before - 1)}. The record and field come from "
                + $"Training Dummy (Attack Stat) Tweak (Workshop 807715809, by Kotegiri), which sets {Format(theirs)}; the value is this mod's tier "
                + $"{tiers[i]} cap, the same as every other trainer's of that tier. "
                + (after == theirs
                    ? "Same value as that mod, so with it still enabled the set counts as already present."
                    : $"With that mod still enabled the set is skipped as changed by another mod and its {Format(theirs)} stays.");
        }
        return sets;
    }

    /// <summary>
    /// The label of the sets this mod adds to the training dummy source for the other training buildings (not in the original mod).
    /// </summary>
    public const string OtherTrainersLabel = "other-trainers";

    /// <summary>
    /// The caps every training building gets, by tier rank (I, II, III): stored 15 / 25 / 35, shown as Max Skill Level 14 / 24 / 34. Tier I is
    /// the original mod's melee value; tiers II and III are lower than its own, at the player's request.
    /// </summary>
    static readonly float[] TierCaps = [15, 25, 35];

    /// <summary>
    /// The other training buildings of the base game (<paramref name="db"/>): every BUILDING whose functionality is BF_TRAINING (function 7),
    /// grouped into chains by <c>upgrades to</c> (tier I has no building upgrading to it), except the records the original mod's sets edit
    /// (<paramref name="taken"/>). A chain of exactly three tiers, all training the same skill, gets this mod's caps by tier rank
    /// (<see cref="TierCaps"/>: 15 / 25 / 35), each a set of its own under the same source and heading, labelled <see cref="OtherTrainersLabel"/>; a chain of another
    /// length, of mixed skills, or a tier the rule would lower is left out (<paramref name="leftOut"/>, with why). Not in the original mod: this
    /// mod's own, at the player's request. Checked against the buildings known today: anything else stops generation for review.
    /// </summary>
    public static List<ChangeSet> OtherTrainers(GameDatabase db, IReadOnlySet<string> taken, out List<string> leftOut)
    {
        const string Rate = "output rate";
        leftOut = [];
        var trainers = db.Records.Values
            .Where(r => r.Type == Meitou.Data.Fcs.FcsRecordType.Building && Function(r) is { } f && f.GetInt("function", -1) == 7)
            .ToDictionary(r => r.StringId, StringComparer.Ordinal);
        var upgraded = trainers.Values.SelectMany(r => r.GetReferences("upgrades to")).Select(x => x.TargetStringId).ToHashSet(StringComparer.Ordinal);
        var sets = new List<ChangeSet>();
        foreach (var root in trainers.Values.Where(r => !upgraded.Contains(r.StringId)).OrderBy(r => r.Name, StringComparer.Ordinal))
        {
            var chain = new List<GameRecord> { root };
            while (chain.Count <= 3 && chain[^1].GetReferences("upgrades to").Select(x => x.TargetStringId).FirstOrDefault(trainers.ContainsKey) is { } next)
                chain.Add(trainers[next]);
            if (chain.Any(r => taken.Contains(r.StringId))) continue;

            string names = string.Join(" / ", chain.Select(r => r.Name.Trim()));
            var stats = chain.Select(r => Function(r)!.GetInt("stat used")).Distinct().ToList();
            if (chain.Count != 3) { leftOut.Add($"{names}: {chain.Count} tiers, not three"); continue; }
            if (stats.Count != 1) { leftOut.Add($"{names}: its tiers train different skills"); continue; }

            string skill = Skill(stats[0]);
            var lowered = chain.Select((r, i) => (r, i)).Where(x => x.r.GetFloat(Rate, 1) > TierCaps[x.i]).ToList();
            if (lowered.Count > 0) { leftOut.Add($"{names}: the rule would lower {lowered[0].r.Name.Trim()}'s cap {lowered[0].r.GetFloat(Rate, 1)}"); continue; }

            for (int i = 0; i < 3; i++)
            {
                var r = chain[i];
                float before = r.GetFloat(Rate, 1), after = TierCaps[i];
                if (before == after) continue;

                string tier = new[] { "I", "II", "III" }[i];
                var edit = new Edit
                {
                    Op = EditOps.Field,
                    Record = r.StringId,
                    RecordName = r.Name,
                    RecordType = r.Type.ToString(),
                    FieldType = FieldTypes.Float,
                    Field = Rate,
                    Expected = RecordValues.Field(r, FieldTypes.Float, Rate),
                    New = Value(after),
                };
                sets.Add(new ChangeSet
                {
                    Id = $"{DummyKey}/{ChangeSets.Slug(DummyHeading)}/{r.StringId}/{OtherTrainersLabel}",
                    Source = DummyKey,
                    Kind = Kinds.Balance,
                    Category = DummyHeading,
                    Description = $"{r.Name.Trim()} (trains {skill}, tier {tier}): skill cap (output rate) {Format(before)} -> {Format(after)}, so its Max "
                        + $"Skill Level is {Format(after - 1)} instead of {Format(before - 1)}: this mod's tier {tier} cap, the same as the melee dummy's of that "
                        + $"tier. Not in Training Dummy (Attack Stat) Tweak: added by this mod at your request, so every trainer keeps step with the melee dummies.",
                    Edits = [edit],
                });
            }
        }

        string[] expected = ["Assassination Dummy", "Assassination Dummy II", "Assassination Dummy III", "Locksmith Training Box",
            "Locksmith Training Box II", "Locksmith Training Box III", "Thief Training Boxes", "Thief Training Boxes II", "Thief Training Boxes III",
            "Training Turret", "Training Turret MkII", "Training Turret MkIII"];
        string[] made = [.. sets.Select(x => x.Edits[0].RecordName.Trim()).Order(StringComparer.Ordinal)];
        if (!made.SequenceEqual(expected) || leftOut.Count > 0)
            throw new InvalidOperationException($"training buildings: made {string.Join(", ", made)}; left out {string.Join("; ", leftOut)}; expected the "
                + "12 of the locksmith and thief boxes, training turrets and assassination dummies: review");
        return sets;

        GameRecord? Function(GameRecord r) => r.GetReferences("functionality").Select(x => db.Find(x.TargetStringId)).FirstOrDefault(x => x is not null);
    }

    /// <summary>
    /// A stat's name as the game shows it, for the descriptions.
    /// </summary>
    static string Skill(int stat) => stat switch
    {
        2 => "Melee Attack",
        10 => "Thieving",
        11 => "Turrets",
        22 => "Assassination",
        37 => "Lockpicking",
        _ => $"stat {stat}",
    };

    static ValueState Value(float v) => new() { State = States.Value, Value = RecordValues.Json(v) };

    static float Number(ValueState s) => s.Value!.Value.GetSingle();

    static string Text(ValueState s) => s.Value!.Value.ValueKind == System.Text.Json.JsonValueKind.Number ? Format(Number(s)) : RecordValues.Text(s);

    static string Format(float v) => v.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);
}
