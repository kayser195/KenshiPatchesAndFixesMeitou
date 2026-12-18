using KenshiPatchesAndFixesMeitou.Model;

namespace DataGen;

/// <summary>
/// Groups a source's edits into change sets: records that need each other (one adds or removes a record another's reference entry names) form one
/// group, applied together; a group of one record is split by rule, so each line of the source's description is its own set. A group under a
/// heading of <see cref="SplitHeadings"/> that only shares records the source adds is split per record (<see cref="Split"/>), and a record's set
/// under a heading of <see cref="SplitByListHeadings"/> is split per kind of list (<see cref="ByList"/>).
/// </summary>
static class ChangeSets
{
    /// <summary>
    /// The headings whose big groups are split per record: Shidan's NPC gear, where 118 NPCs join one group only because each names the four
    /// placeholder limbs Shidan adds, so one NPC another mod re-equipped skipped all of them; and UPK's Gameplay, where 24 AI packages join the
    /// Guards Give a Shit set only because each names the AI package or task UPK adds, so one package another mod changed skipped all of them.
    /// </summary>
    public static readonly HashSet<(string Source, string Category)> SplitHeadings = [("shidan", "NPC gear"), ("upk", "Gameplay")];

    /// <summary>
    /// The headings whose one-record sets are split further, one set per kind of list (<see cref="ByList"/>): Shidan's NPC gear, where an NPC's
    /// weapons, clothing, robot limbs and carried items are independent lists, so another mod changing one weapon entry skipped its clothing and
    /// limbs too.
    /// </summary>
    public static readonly HashSet<(string Source, string Category)> SplitByListHeadings = [("shidan", "NPC gear")];

    /// <summary>
    /// Lists whose edits go in another list's set: <c>weapon level</c> (the maker, so the quality, of the NPC's weapons) with <c>weapons</c>, and
    /// <c>armour grade</c> (the quality of its clothing) with <c>clothing</c>.
    /// </summary>
    static readonly Dictionary<string, string> ListPartners = new(StringComparer.Ordinal)
    {
        ["weapon level"] = "weapons",
        ["armour grade"] = "clothing",
    };

    /// <summary>
    /// The order of a record's by-list sets, and their names in descriptions; other lists follow in name order, then edits outside a list.
    /// </summary>
    static readonly (string List, string Name)[] ListNames =
        [("robot limbs", "prosthetic robot limbs"), ("weapons", "weapons"), ("clothing", "clothing"), ("inventory", "carried items")];

    /// <summary>
    /// The fewest records a group needs before it is split or named as a candidate.
    /// </summary>
    const int SplitFrom = 4;

    /// <summary>
    /// The change sets of <paramref name="edits"/>, labelled by <paramref name="rule"/>; edits whose rule is <see cref="Rule.LeftOut"/> are
    /// dropped. Groups of several records whose edits fall under different rules take their anchor record's rule, and are listed in
    /// <paramref name="notes"/>. The sets are ordered by <paramref name="headings"/>, then id.
    /// </summary>
    public static List<ChangeSet> Build(string source, List<Edit> edits, string[] headings, Func<Edit, IReadOnlyList<Edit>, Rule> rule,
        List<string> notes)
    {
        var byRecord = edits.GroupBy(e => e.Record).ToDictionary(g => g.Key, g => (IReadOnlyList<Edit>)[.. g]);
        var rules = edits.ToDictionary(e => e, e => rule(e, byRecord[e.Record]));
        var sets = new List<ChangeSet>();
        var byList = new List<ByListSplit>();
        foreach (var group in Groups(edits, rules))
        {
            var kept = group.Where(e => rules[e] != Rule.LeftOut).ToList();
            if (kept.Count == 0) continue;

            var records = kept.Select(e => e.Record).Distinct().ToList();
            if (records.Count == 1)
            {
                foreach (var g in kept.GroupBy(e => rules[e]))
                {
                    if (SplitByListHeadings.Contains((source, g.Key.Category))) sets.AddRange(ByListSets(source, g.Key, [.. g], null, byList));
                    else sets.Add(Set(source, g.Key, [.. g]));
                }
                continue;
            }

            var groupRule = AnchorRule(kept, rules, notes);
            string why = "";
            var split = records.Count >= SplitFrom ? Split(kept, out why) : null;
            if (split is null)
            {
                if (records.Count >= SplitFrom && SplitHeadings.Contains((source, groupRule.Category)))
                    notes.Add($"kept whole under '{groupRule.Category}': group of {records.Count} records ({kept.Count} edits): {why}");
                sets.Add(Set(source, groupRule, kept));
            }
            else if (!SplitHeadings.Contains((source, groupRule.Category)))
            {
                notes.Add($"split candidate, kept whole: {Set(source, groupRule, kept).Id}: {records.Count} records, {kept.Count} edits; "
                    + $"{split.Parts.Count} parts after the {split.Shared.Select(e => e.Record).Distinct().Count()} added records' set{why}");
                sets.Add(Set(source, groupRule, kept));
            }
            else
            {
                var made = SplitSets(source, groupRule, split, byList).ToList();
                sets.AddRange(made);
                notes.Add($"split under '{groupRule.Category}': group of {records.Count} records ({kept.Count} edits) into the added records' set "
                    + $"({split.Shared.Count} edits) and {split.Parts.Count} parts of their own ({made.Count - 1} sets, "
                    + $"{made.Count(s => s.Requires is not null)} requiring it){why}");
            }
        }

        foreach (var g in byList.GroupBy(b => b.Category))
        {
            var together = g.SelectMany(b => b.Together).ToList();
            var whole = g.Where(b => b.Whole is not null).Select(b => b.Whole!).ToList();
            notes.Add($"split by list under '{g.Key}': {g.Count()} sets into {g.Sum(b => b.Sets)} (one per kind of list: "
                + $"{string.Join(", ", g.SelectMany(b => b.Kinds).GroupBy(k => k).OrderByDescending(k => k.Count()).Select(k => $"{k.Key} {k.Count()}"))})"
                + (together.Count == 0 ? "" : $"; kept together across lists: {string.Join("; ", together)}")
                + (whole.Count == 0 ? "" : $"; kept whole: {string.Join("; ", whole)}"));
        }

        return Order([.. sets.OrderBy(s => Array.IndexOf(headings, s.Category)).ThenBy(s => s.Id, StringComparer.Ordinal)]);
    }

    /// <summary>
    /// What splitting one set by list did, for DataGen's notes: the kinds of list its sets hold, the lists kept together and why, or why the set
    /// was kept whole.
    /// </summary>
    sealed record ByListSplit(string Category, int Sets, List<string> Kinds, List<string> Together, string? Whole);

    /// <summary>
    /// The sets of <paramref name="edits"/> under a heading of <see cref="SplitByListHeadings"/>, one per kind of list (<see cref="ByList"/>), each
    /// requiring <paramref name="shared"/> when an edit of it names a record that set adds.
    /// </summary>
    static IEnumerable<ChangeSet> ByListSets(string source, Rule rule, List<Edit> edits, ChangeSet? shared, List<ByListSplit> tally)
    {
        var added = shared?.Edits.Where(e => e.Op == EditOps.AddRecord).Select(e => e.Record).ToHashSet(StringComparer.Ordinal) ?? [];
        var parts = ByList(edits, out var together, out string? whole);
        tally.Add(new ByListSplit(rule.Category, parts.Count, [.. parts.Select(p => p.Name)], together, whole));
        foreach (var (name, lists, part) in parts)
        {
            string what = lists.Count == 0 ? "its edits outside an equipment list"
                : $"its {name} only (the {string.Join(" and ", lists.Select(l => $"'{l}'"))} list{(lists.Count > 1 ? "s" : "")})";
            var set = Set(source, rule with { Description = $"{rule.Description} This set: {what}." }, part, name);
            if (shared is not null && part.SelectMany(Targets).Any(added.Contains)) set.Requires = [shared.Id];
            yield return set;
        }
    }

    /// <summary>
    /// <paramref name="edits"/> in parts that can apply without one another, each named by its kind of list. The grouping rules:
    /// <list type="number">
    /// <item>All of one list's entries on a record stay together: a removed entry and the entry replacing it, a left and right limb or both arms
    /// and both legs, and the placeholder limbs that weigh against the real ones in a draw all sit in the same list.</item>
    /// <item>A list that only qualifies another joins it (<see cref="ListPartners"/>: <c>weapon level</c> with <c>weapons</c>).</item>
    /// <item>An entry moved between lists (one target removed from a list and added to another) joins those lists.</item>
    /// <item>Edits that are not list entries (fields, renames) form one part.</item>
    /// <item>Edits on more than one record (records whose edits name each other) are not split: <paramref name="whole"/> says why.</item>
    /// </list>
    /// <paramref name="together"/> lists the lists joined by rules 2 and 3.
    /// </summary>
    static List<(string Name, List<string> Lists, List<Edit> Edits)> ByList(List<Edit> edits, out List<string> together, out string? whole)
    {
        together = [];
        whole = null;
        var records = edits.Select(e => e.Record).Distinct().ToList();
        if (records.Count > 1)
        {
            whole = $"{string.Join(", ", records)}: edits on {records.Count} records that name one another";
            return [("equipment", [.. edits.Select(e => e.List).OfType<string>().Distinct().Order(StringComparer.Ordinal)], edits)];
        }

        const string NoList = "\u0001";
        string Unit(Edit e) => e.Op == EditOps.Reference && e.List is { } list ? ListPartners.GetValueOrDefault(list, list) : NoList;

        var parent = new Dictionary<string, string>();
        foreach (var e in edits) Find(parent, Unit(e));
        foreach (var e in edits.Where(e => e.List is { } l && ListPartners.ContainsKey(l)))
        {
            together.Add($"{e.RecordName.Trim()} '{e.List}' with '{ListPartners[e.List!]}'");
        }

        var moved = edits.Where(e => e.Op == EditOps.Reference && e.Target is not null).GroupBy(e => e.Target!);
        foreach (var g in moved)
        {
            var removedFrom = g.Where(e => e.New.State == States.Removed).Select(Unit).Distinct().ToList();
            var addedTo = g.Where(e => e.Expected.State == States.Absent).Select(Unit).Distinct().ToList();
            foreach (string from in removedFrom)
            {
                foreach (string to in addedTo.Where(t => t != from))
                {
                    Union(parent, from, to);
                    together.Add($"{g.First().RecordName.Trim()} '{from}' with '{to}' ({g.First().TargetName ?? g.Key} moves between them)");
                }
            }
        }

        int Rank(string unit) => Array.FindIndex(ListNames, n => n.List == unit) is int i and >= 0 ? i : unit == NoList ? int.MaxValue : ListNames.Length;
        return [.. edits
            .GroupBy(e => Find(parent, Unit(e)))
            .Select(g =>
            {
                var units = g.Select(Unit).Distinct().OrderBy(Rank).ThenBy(u => u, StringComparer.Ordinal).ToList();
                var lists = g.Select(e => e.List).OfType<string>().Distinct().OrderBy(l => Rank(ListPartners.GetValueOrDefault(l, l)))
                    .ThenBy(l => ListPartners.ContainsKey(l) ? 1 : 0).ThenBy(l => l, StringComparer.Ordinal).ToList();
                string name = units[0] == NoList ? "fields"
                    : string.Join(" and ", units.Select(u => Array.Find(ListNames, n => n.List == u).Name ?? u));
                return (Rank: Rank(units[0]), Name: name, Lists: lists, Edits: g.ToList());
            })
            .OrderBy(p => p.Rank)
            .ThenBy(p => p.Name, StringComparer.Ordinal)
            .Select(p => (p.Name, p.Lists, p.Edits))];
    }

    /// <summary>
    /// A group split per record: the edits of the records the source adds, and the other records' edits in parts (a record alone, or records
    /// whose edits name each other).
    /// </summary>
    sealed record Splitting(List<Edit> Shared, List<List<Edit>> Parts);

    /// <summary>
    /// How <paramref name="group"/> splits, or null when it does not (<paramref name="why"/> says why; on a split, it lists the records kept
    /// together). It splits when the records it adds are what joins it: no record removed (an entry naming a removed record has to go with the
    /// removal), and no added record naming another record of the group. Records whose edits name one another stay in one part.
    /// </summary>
    static Splitting? Split(List<Edit> group, out string why)
    {
        why = "";
        if (group.Any(e => e.Op == EditOps.RemoveRecord))
        {
            why = "it removes records, and the entries naming them go with the removal";
            return null;
        }

        var added = group.Where(e => e.Op == EditOps.AddRecord).Select(e => e.Record).ToHashSet(StringComparer.Ordinal);
        var shared = group.Where(e => added.Contains(e.Record)).ToList();
        var others = group.Where(e => !added.Contains(e.Record)).GroupBy(e => e.Record).ToDictionary(g => g.Key, g => g.ToList(), StringComparer.Ordinal);
        if (shared.SelectMany(Targets).FirstOrDefault(others.ContainsKey) is { } named)
        {
            why = $"an added record names {named}, a record of the group";
            return null;
        }

        if (others.Count < 2)
        {
            why = "one record besides the added ones";
            return null;
        }

        var parent = new Dictionary<string, string>();
        var together = new List<string>();
        foreach (var (record, edits) in others)
        {
            Find(parent, record);
            foreach (var e in edits)
            {
                foreach (string target in Targets(e).Where(t => t != record && others.ContainsKey(t)))
                {
                    Union(parent, record, target);
                    together.Add($"{e.RecordName.Trim()} ({record}) {e.List ?? e.Field ?? e.Op} names {target}");
                }
            }
        }

        var parts = others.GroupBy(o => Find(parent, o.Key)).Select(g => g.SelectMany(o => o.Value).ToList()).ToList();
        if (parts.Count < 2)
        {
            why = "its other records' edits all name one another";
            return null;
        }

        why = together.Count == 0
            ? "; every other record's edits name only base records or the added ones"
            : $"; kept together where edits name another record of the group: {string.Join("; ", together.Distinct())}";
        return new Splitting(shared, parts);
    }

    /// <summary>
    /// The sets of a split group: the added records' set first (its description names them), then one set per part, each requiring the added
    /// records' set when an edit of it names one of them. Under a heading of <see cref="SplitByListHeadings"/>, each part is split further by list.
    /// </summary>
    static IEnumerable<ChangeSet> SplitSets(string source, Rule rule, Splitting split, List<ByListSplit> tally)
    {
        var added = split.Shared.Where(e => e.Op == EditOps.AddRecord).ToList();
        var names = added.Select(e => e.Record).ToHashSet(StringComparer.Ordinal);
        string list = string.Join(", ", added.OrderBy(e => e.Record, StringComparer.Ordinal).Select(e => $"'{e.RecordName.Trim()}'"));
        bool byList = SplitByListHeadings.Contains((source, rule.Category));
        int needing = byList
            ? split.Parts.Sum(p => ByList(p, out _, out _).Count(x => x.Edits.SelectMany(Targets).Any(names.Contains)))
            : split.Parts.Count(p => p.SelectMany(Targets).Any(names.Contains));
        var shared = Set(source, rule with
        {
            Description = $"{rule.Description} This set adds the records {needing} other sets of this heading name ({list}); each of those needs it.",
        }, split.Shared);
        yield return shared;

        foreach (var part in split.Parts)
        {
            if (byList)
            {
                foreach (var s in ByListSets(source, rule, part, shared, tally)) yield return s;
                continue;
            }

            var set = Set(source, rule, part);
            if (part.SelectMany(Targets).Any(names.Contains)) set.Requires = [shared.Id];
            yield return set;
        }
    }

    /// <summary>
    /// <paramref name="sets"/> with each set a later one requires moved just before the first set requiring it.
    /// </summary>
    static List<ChangeSet> Order(List<ChangeSet> sets)
    {
        var byId = sets.ToDictionary(s => s.Id, StringComparer.Ordinal);
        var done = new HashSet<string>(StringComparer.Ordinal);
        var ordered = new List<ChangeSet>(sets.Count);
        void Add(ChangeSet set)
        {
            if (!done.Add(set.Id)) return;
            foreach (string id in set.Requires ?? []) Add(byId[id]);
            ordered.Add(set);
        }

        foreach (var set in sets) Add(set);
        return ordered;
    }

    /// <summary>
    /// The edits in groups joined by reference entries naming a record the source adds or removes. A record's edits are split by heading first,
    /// so only the edits under the heading of the one that names the added record join it (an NPC's equipment joins the limbs it adds, its race
    /// does not).
    /// </summary>
    static IEnumerable<List<Edit>> Groups(List<Edit> edits, Dictionary<Edit, Rule> rules)
    {
        string Node(Edit e) => e.Record + "\u0001" + rules[e].Category;

        var changed = edits.Where(e => e.Op is EditOps.AddRecord or EditOps.RemoveRecord).GroupBy(e => e.Record).ToDictionary(g => g.Key, g => Node(g.First()));
        var parent = new Dictionary<string, string>();
        foreach (var e in edits)
        {
            Find(parent, Node(e));
            foreach (string target in Targets(e).Where(changed.ContainsKey)) Union(parent, Node(e), changed[target]);
        }

        return edits.GroupBy(e => Find(parent, Node(e))).Select(g => g.ToList());
    }

    /// <summary>
    /// The records an edit names: its reference target, or an added record's reference targets.
    /// </summary>
    static IEnumerable<string> Targets(Edit e)
    {
        if (e.Target is { } target) yield return target;
        if (e.Content is null) yield break;

        foreach (var r in e.Content.References) yield return r.Target;
    }

    /// <summary>
    /// Union-find: the group's root record.
    /// </summary>
    static string Find(Dictionary<string, string> parent, string record)
    {
        if (!parent.TryGetValue(record, out string? up))
        {
            parent[record] = record;
            return record;
        }

        return up == record ? record : parent[record] = Find(parent, up);
    }

    /// <summary>
    /// Union-find: joins two records' groups.
    /// </summary>
    static void Union(Dictionary<string, string> parent, string a, string b)
    {
        string ra = Find(parent, a);
        string rb = Find(parent, b);
        if (ra != rb) parent[rb] = ra;
    }

    /// <summary>
    /// A group's rule: its edits' one rule; else, when they share a heading, that heading with every line of theirs (most edits first) and the
    /// kind most of them have; else the rule of its anchor (the record of a type other than a dialogue action, line, AI task or stats with the
    /// most edits), noted for review.
    /// </summary>
    static Rule AnchorRule(List<Edit> group, Dictionary<Edit, Rule> rules, List<string> notes)
    {
        var counts = group.GroupBy(e => rules[e]).OrderByDescending(g => g.Count()).ToList();
        if (counts.Count == 1) return counts[0].Key;

        if (counts.Select(g => g.Key.Category).Distinct().Count() == 1)
        {
            string kind = group.GroupBy(e => rules[e].Kind).OrderByDescending(g => g.Count()).First().Key;
            // The id's label continues from each rule's own label as the joined description's would (Crunk's ids stay as first generated).
            string? label = counts.Any(g => g.Key.Label is not null)
                ? string.Join("-", counts.Select(g => g.Key.Label ?? Slug(g.Key.Description)))
                : null;
            return new Rule(kind, counts[0].Key.Category, string.Join(" ", counts.Select(g => g.Key.Description)), label);
        }

        var anchor = group
            .GroupBy(e => e.Record)
            .OrderBy(g => g.First().RecordType is "DialogAction" or "DialogueLine" or "AiTask" or "Stats" ? 1 : 0)
            .ThenByDescending(g => g.Count())
            .First()
            .First();
        var others = counts.Select(g => g.Key.Category).Where(c => c != rules[anchor].Category).Distinct();
        notes.Add($"group of {group.Select(e => e.Record).Distinct().Count()} records under '{rules[anchor].Category}' "
            + $"(anchor {anchor.RecordName} {anchor.Record}; also {string.Join(", ", others)})");
        return rules[anchor];
    }

    /// <summary>
    /// One change set; its id names the source, the heading, its first record and its line of the description, then <paramref name="part"/> (the
    /// kind of list of a set split by list).
    /// </summary>
    static ChangeSet Set(string source, Rule rule, List<Edit> edits, string? part = null)
    {
        string first = edits.Select(e => e.Record).Order(StringComparer.Ordinal).First();
        string line = rule.Label ?? Slug(rule.Description);
        return new ChangeSet
        {
            Id = $"{source}/{Slug(rule.Category)}/{first}/{line[..Math.Min(24, line.Length)]}{(part is null ? "" : "/" + Slug(part))}",
            Source = source,
            Kind = rule.Kind,
            Category = rule.Category,
            Description = rule.Description,
            Edits = edits,
        };
    }

    /// <summary>
    /// Lowercase letters and digits with dashes.
    /// </summary>
    internal static string Slug(string text) =>
        string.Join('-', new string([.. text.ToLowerInvariant().Select(c => char.IsAsciiLetterOrDigit(c) ? c : ' ')])
            .Split(' ', StringSplitOptions.RemoveEmptyEntries));
}
