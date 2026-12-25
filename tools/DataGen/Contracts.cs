using KenshiPatchesAndFixesMeitou.Model;
using Meitou.Data;
using Meitou.Data.Fcs;

namespace DataGen;

/// <summary>
/// "Longer mercenary contracts" (0.2.0, source <c>longercontracts</c>): this mod's own records, written from the base game's data alone. Clean-room:
/// no other mod's file, record, id or text is read (in particular not More Mercenary Contract Options, whose page forbids re-uploading); the only
/// inputs are the merged base game (gamedata.base, Newwworld.mod, Dialogue.mod, rebirth.mod) and the user's description ("longer mercenary
/// contract options at the same price rate the base game already uses").
/// <para>
/// What the base game does: a mercenary's hire menu is a dialogue line whose child lines are the player's options. Each option line names the AI
/// package the squad follows and for how many hours (its <c>AI contract</c> entry: <c>Bodyguard</c> or <c>contract Mercenary outpost guard</c>, the
/// entry's first value the hours), a money condition (a dialogue action, the entry's first value the price: the option shows only when the player
/// has that much) and a money effect (a dialogue action taking that price). Six such menus exist (<see cref="Menus"/>); in each, every option costs
/// the same per hour: 2000 cats a day (bodyguards), 1000 or 1500 cats a day (outpost guards).
/// </para>
/// <para>
/// What this adds: each menu continues its own steps (doubling, or adding two days) up to 16 days, twice the base game's longest contract (8 days),
/// at exactly the menu's own rate per hour. Each new option is a new line with a new condition and effect, copies of the menu's longest option
/// with only the hours, the price and the text changed, under ids of this mod's own (<c>&lt;n&gt;-KenshiPatchesAndFixesMeitou.mod</c>), and is
/// added to the menu's line list. The base game's options and prices are not touched.
/// </para>
/// </summary>
static class Contracts
{
    public const string Key = "longercontracts";

    public const string Name = "Longer mercenary contracts";

    /// <summary>
    /// The heading (and settings row) of the sets.
    /// </summary>
    public const string Category = "Longer mercenary contracts";

    /// <summary>
    /// The file name in the new records' ids.
    /// </summary>
    const string IdFile = "KenshiPatchesAndFixesMeitou.mod";

    /// <summary>
    /// The longest contract offered: 16 days, twice the base game's longest (8 days).
    /// </summary>
    public const int MaxHours = 16 * 24;

    /// <summary>
    /// The base game's hire menus: a label, and the line(s) listing the options (two lines share one option list in the Dialogue.mod copies).
    /// </summary>
    public static readonly (string Label, string[] Parents)[] Menus =
    [
        ("bodyguard hire, 6 hours to 2 days", ["5075-gamedata.base"]),
        ("bodyguard hire, 1 or 2 days", ["5469-gamedata.base"]),
        ("bodyguard hire, 1 or 2 days (Dialogue.mod)", ["44945-Dialogue.mod", "44784-Dialogue.mod"]),
        ("outpost guard hire, 2 to 8 days", ["5475-gamedata.base"]),
        ("outpost guard hire, 2 to 8 days (Dialogue.mod)", ["44946-Dialogue.mod", "44786-Dialogue.mod"]),
        ("outpost guard hire, 2 to 8 days (rebirth.mod)", ["98468-__March 18.mod"]),
    ];

    /// <summary>
    /// One base option: its line, hours, price, condition and effect.
    /// </summary>
    public sealed record Option(GameRecord Line, int Hours, int Price, GameRecord Condition, GameRecord Effect);

    /// <summary>
    /// One menu as the base game has it, and what this mod adds: the rate (cats per day), the step, the new lengths.
    /// </summary>
    public sealed record Plan(string Label, string[] Parents, List<Option> Options, int PerDay, string Step, List<int> NewHours);

    /// <summary>
    /// Reads every menu from <paramref name="db"/> and works out its rate and new lengths; throws when a menu is not as described.
    /// </summary>
    public static List<Plan> Plans(GameDatabase db)
    {
        var plans = new List<Plan>();
        foreach (var (label, parents) in Menus)
        {
            var lists = parents.Select(p => (db.Find(p) ?? throw new InvalidOperationException($"contracts: {p} is not in the base game"))
                .GetReferences("lines").Select(r => r.TargetStringId).ToList()).ToList();
            if (lists.Skip(1).Any(l => !l.SequenceEqual(lists[0])))
                throw new InvalidOperationException($"contracts: {string.Join(" and ", parents)} do not list the same options");

            var options = new List<Option>();
            foreach (string id in lists[0])
            {
                var line = db.Find(id)!;
                var contract = line.GetReferences("AI contract").ToList();
                if (contract.Count == 0) continue;

                var cond = line.GetReferences("conditions").Single();
                var eff = line.GetReferences("effects").Single();
                int hours = contract.Single().Values.Value0, price = cond.Values.Value0;
                if (eff.Values.Value0 != price) throw new InvalidOperationException($"contracts: {id} checks {price} but takes {eff.Values.Value0}");
                options.Add(new Option(line, hours, price, db.Find(cond.TargetStringId)!, db.Find(eff.TargetStringId)!));
            }

            if (options.Count < 2) throw new InvalidOperationException($"contracts: {label} has {options.Count} paid options");
            // The rate: every option's price per day must be the same whole number of cats.
            var perDay = options.Select(o => (o.Price * 24) % o.Hours == 0 ? o.Price * 24 / o.Hours : -1).Distinct().ToList();
            if (perDay.Count != 1 || perDay[0] <= 0)
                throw new InvalidOperationException($"contracts: {label} has no single rate: {string.Join(", ", options.Select(o => $"{o.Hours} h {o.Price}"))}");

            // The step: doubling (6, 12, 24, 48 hours) or adding the same hours (48, 96, 144, 192).
            var hoursList = options.Select(o => o.Hours).OrderBy(h => h).ToList();
            bool doubling = hoursList.Zip(hoursList.Skip(1)).All(p => p.Second == p.First * 2);
            int add = hoursList[1] - hoursList[0];
            bool adding = hoursList.Zip(hoursList.Skip(1)).All(p => p.Second - p.First == add);
            if (!doubling && !adding) throw new InvalidOperationException($"contracts: {label} has no regular step: {string.Join(", ", hoursList)}");

            var next = new List<int>();
            for (int h = doubling ? hoursList[^1] * 2 : hoursList[^1] + add; h <= MaxHours; h = doubling ? h * 2 : h + add) next.Add(h);
            if (next.Count == 0 || next[^1] != MaxHours) throw new InvalidOperationException($"contracts: {label}'s steps do not reach {MaxHours} hours");
            plans.Add(new Plan(label, parents, options, perDay[0], doubling ? "doubling" : $"+{add / 24} days", next));
        }
        return plans;
    }

    /// <summary>
    /// The data file: one change set per menu, adding its new option lines with their conditions and effects, and the entries naming them on the
    /// menu's line(s).
    /// </summary>
    public static DataFile Build(GameDatabase db, IReadOnlyList<DataFile> earlier, out List<Plan> plans)
    {
        plans = Plans(db);
        int n = 0;
        var sets = new List<ChangeSet>();
        foreach (var plan in plans)
        {
            var template = plan.Options.OrderBy(o => o.Hours).Last();
            var edits = new List<Edit>();
            var lines = new List<(string Id, int Hours, int Price)>();
            foreach (int hours in plan.NewHours)
            {
                int price = checked(plan.PerDay * hours / 24);
                if (price * 24 != plan.PerDay * hours) throw new InvalidOperationException($"contracts: {hours} h is not a whole price at {plan.PerDay} a day");

                string lineId = $"{++n}-{IdFile}", condId = $"{++n}-{IdFile}", effId = $"{++n}-{IdFile}";
                edits.Add(Added(condId, template.Condition, Copy(template.Condition), []));
                edits.Add(Added(effId, template.Effect, Copy(template.Effect), []));
                var fields = Copy(template.Line);
                foreach (var f in fields.Where(f => f.FieldType == FieldTypes.String && f.Field.StartsWith("text", StringComparison.Ordinal)).ToList())
                    fields.Remove(f);
                fields.Insert(0, new FieldValue(FieldTypes.String, "text0", RecordValues.Json(Text(template.Line.GetString("text0") ?? "", hours, price))));
                var refs = new List<ReferenceValue>();
                foreach (string list in template.Line.ReferenceLists)
                {
                    foreach (var r in template.Line.GetReferences(list))
                    {
                        refs.Add(list switch
                        {
                            "AI contract" => new ReferenceValue(list, r.TargetStringId, [hours, r.Values.Value1, r.Values.Value2]),
                            "conditions" => new ReferenceValue(list, condId, [price, r.Values.Value1, r.Values.Value2]),
                            "effects" => new ReferenceValue(list, effId, [price, r.Values.Value1, r.Values.Value2]),
                            _ => new ReferenceValue(list, r.TargetStringId, [r.Values.Value0, r.Values.Value1, r.Values.Value2]),
                        });
                    }
                }
                edits.Add(Added(lineId, template.Line, fields, refs));
                lines.Add((lineId, hours, price));
            }

            foreach (string parentId in plan.Parents)
            {
                var parent = db.Find(parentId)!;
                var entry = parent.GetReferences("lines").First(r => r.TargetStringId == template.Line.StringId).Values;
                foreach (var (lineId, _, _) in lines)
                {
                    edits.Add(new Edit
                    {
                        Op = EditOps.Reference,
                        Record = parentId,
                        RecordName = parent.Name,
                        RecordType = parent.Type.ToString(),
                        List = "lines",
                        Target = lineId,
                        TargetName = template.Line.Name,
                        Expected = RecordValues.Reference(parent, "lines", lineId),
                        New = new ValueState { State = States.Value, Values = [entry.Value0, entry.Value1, entry.Value2] },
                    });
                }
            }

            foreach (var e in edits) e.Id = $"{Key}:{EditKeys.Of(e)}";
            sets.Add(new ChangeSet
            {
                Id = $"{Key}/{ChangeSets.Slug(Category)}/{plan.Parents[0]}/{ChangeSets.Slug(plan.Label)[..Math.Min(24, ChangeSets.Slug(plan.Label).Length)]}",
                Source = Key,
                Kind = Kinds.Qol,
                Category = Category,
                Description = $"Mercenary {plan.Label} (the base game's menu on {string.Join(" and ", plan.Parents)}: "
                    + $"{string.Join(", ", plan.Options.OrderBy(o => o.Hours).Select(o => Length(o.Hours)))} at {plan.PerDay} cats a day): adds "
                    + $"{string.Join(", ", lines.Select(l => $"{Length(l.Hours)} for {l.Price} cats"))}, the same rate, continuing its steps "
                    + $"({plan.Step}) up to 16 days. New lines of this mod's own; the base game's options and prices are unchanged.",
                Edits = edits,
            });
        }

        // An earlier source's fix that adds an entry, to a record it adds, on a menu's options (the Unofficial Patches' extra effect on the
        // Dialogue.mod menus' options, "so they don't count as monologuing"): the new options get the same, a copy of that record of this mod's
        // own, in a set needing that source's set (so it follows that source's toggles) and the menu's set.
        var fixes = new List<string>();
        foreach (var (plan, menuSet) in plans.Zip(sets.ToList()))
        {
            var template = plan.Options.OrderBy(o => o.Hours).Last().Line.StringId;
            var newLines = menuSet.Edits.Where(e => e.Op == EditOps.AddRecord && e.RecordType == "DialogueLine").ToList();
            foreach (var set in earlier.SelectMany(f => f.ChangeSets))
            {
                var added = set.Edits.Where(e => e.Op == EditOps.AddRecord).ToDictionary(e => e.Record, StringComparer.Ordinal);
                foreach (var entry in set.Edits.Where(e => e.Op == EditOps.Reference && e.Record == template && e.Expected.State == States.Absent))
                {
                    if (!added.TryGetValue(entry.Target!, out var record))
                        throw new InvalidOperationException($"contracts: {set.Id} adds a '{entry.List}' entry to {template} naming a record it does not add: review");

                    var edits = new List<Edit>();
                    foreach (var line in newLines)
                    {
                        string id = $"{++n}-{IdFile}";
                        edits.Add(new Edit
                        {
                            Op = EditOps.AddRecord,
                            Record = id,
                            RecordName = record.RecordName,
                            RecordType = record.RecordType,
                            Expected = RecordValues.Absent,
                            New = RecordValues.Present,
                            Content = new RecordContent { Fields = [.. record.Content!.Fields], References = [.. record.Content.References] },
                        });
                        edits.Add(new Edit
                        {
                            Op = EditOps.Reference,
                            Record = line.Record,
                            RecordName = line.RecordName,
                            RecordType = line.RecordType,
                            List = entry.List,
                            Target = id,
                            TargetName = record.RecordName,
                            Expected = RecordValues.Absent,
                            New = entry.New,
                        });
                    }
                    foreach (var e in edits) e.Id = $"{Key}:{EditKeys.Of(e)}";
                    sets.Add(new ChangeSet
                    {
                        Id = $"{menuSet.Id}/as-{set.Source}",
                        Source = Key,
                        Kind = Kinds.Qol,
                        Category = Category,
                        Description = $"The new options of the {plan.Label} get the fix {set.Source} makes to the menu's own options ({set.Id}: a "
                            + $"'{entry.List}' entry naming a {record.RecordType} with {string.Join(", ", record.Content!.Fields.Select(f => $"{f.Field} {f.Value}"))}), "
                            + $"as copies of this mod's own. Needs that set (so it follows {set.Source}'s toggles) and the menu's set.",
                        Edits = edits,
                        Requires = [set.Id, menuSet.Id],
                    });
                    fixes.Add($"{plan.Label}: {set.Id}");
                }
            }
        }
        Console.WriteLine($"contracts: earlier fixes given to the new options: {(fixes.Count == 0 ? "none" : string.Join("; ", fixes))}");
        if (fixes.Count != 2 || !fixes.All(f => f.Contains("Dialogue.mod") && f.Contains(": upk/")))
            throw new InvalidOperationException($"contracts: {fixes.Count} earlier fixes on the menus' options; expected the Unofficial Patches' on the two Dialogue.mod menus: review");

        return new DataFile
        {
            Source = Key,
            SourceName = Name,
            SourceFile = "",
            GeneratedFrom = $"written by tools/DataGen from {string.Join(", ", db.Files)} alone (no other mod read)",
            LeftOut = [],
            ChangeSets = sets,
        };
    }

    /// <summary>
    /// A length in words: "6 hours", "1 day", "16 days".
    /// </summary>
    public static string Length(int hours) => hours % 24 != 0 ? $"{hours} hours" : hours == 24 ? "1 day" : $"{hours / 24} days";

    /// <summary>
    /// The new option's text, in the style of the menu's own options: "Four days [8000 cats]" where they spell the length and show the price,
    /// "10 days" where they give the number alone.
    /// </summary>
    static string Text(string template, int hours, int price)
    {
        int days = hours / 24;
        if (System.Text.RegularExpressions.Regex.IsMatch(template, @"^\d+ days?$")) return $"{days} days";
        if (System.Text.RegularExpressions.Regex.IsMatch(template, @"^[A-Za-z ]+\[\d+ cats\]$")) return $"{Words(days)} days [{price} cats]";
        throw new InvalidOperationException($"contracts: no text style for an option like '{template}'");
    }

    /// <summary>
    /// A number of days in words (the lengths this adds).
    /// </summary>
    static string Words(int days) => days switch
    {
        4 => "Four",
        8 => "Eight",
        16 => "Sixteen",
        _ => throw new InvalidOperationException($"contracts: no word for {days} days"),
    };

    /// <summary>
    /// A record's fields, for a copy.
    /// </summary>
    static List<FieldValue> Copy(GameRecord r)
    {
        var fields = new List<FieldValue>();
        foreach (var (k, v) in r.Bools.Where(b => b.Key != FcsRecord.RemovedKey)) fields.Add(new(FieldTypes.Bool, k, RecordValues.Json(v)));
        foreach (var (k, v) in r.Ints) fields.Add(new(FieldTypes.Int, k, RecordValues.Json(v)));
        foreach (var (k, v) in r.Floats) fields.Add(new(FieldTypes.Float, k, RecordValues.Json(v)));
        foreach (var (k, v) in r.Strings) fields.Add(new(FieldTypes.String, k, RecordValues.Json(v)));
        if (r.Vector3S.Count > 0 || r.Vector4S.Count > 0 || r.Filenames.Count > 0)
            throw new InvalidOperationException($"contracts: {r.StringId} has vector or file fields this copy does not carry");
        return fields;
    }

    /// <summary>
    /// An added record of <paramref name="like"/>'s type and name.
    /// </summary>
    static Edit Added(string id, GameRecord like, List<FieldValue> fields, List<ReferenceValue> refs) => new()
    {
        Op = EditOps.AddRecord,
        Record = id,
        // The editor's default name for the type, as the base game's own lines and actions mostly have.
        RecordName = like.Type == FcsRecordType.DialogueLine ? "DIALOGUE_LINE" : "DIALOG_ACTION",
        RecordType = like.Type.ToString(),
        Expected = RecordValues.Absent,
        New = RecordValues.Present,
        Content = new RecordContent { Fields = fields, References = refs },
    };
}
