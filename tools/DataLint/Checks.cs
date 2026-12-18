using System.Globalization;
using System.Text.RegularExpressions;
using Meitou.Data;
using Meitou.Data.Fcs;

namespace DataLint;

/// <summary>
/// The checks: each walks the merged data in ordinal string id order and names, for each finding, the file that causes it (<see cref="Origins"/>).
/// </summary>
static partial class Checks
{
    #region Run

    /// <summary>
    /// Every finding of <paramref name="db"/>, in class order, then by the causing file's place in the load order, then by record id.
    /// </summary>
    public static List<Finding> Run(GameDatabase db, Origins origins)
    {
        var records = db.Records.Values.OrderBy(r => r.StringId, StringComparer.Ordinal).ToList();
        var context = new Context(db, origins, records);
        var findings = new List<Finding>();
        findings.AddRange(MissingReferences(context));
        findings.AddRange(ChangesOfUndefined(context));
        findings.AddRange(OrphanLines(context));
        findings.AddRange(ContradictoryConditions(context));
        findings.AddRange(DuplicateSiblings(context));
        findings.AddRange(IdenticalRecords(context));
        findings.AddRange(NameSpaces(context));
        findings.AddRange(Typos(context));

        var order = origins.Files.Select((f, i) => (f, i)).ToDictionary(x => x.f, x => x.i, StringComparer.Ordinal);
        return
        [
            .. findings
                .OrderBy(f => FindingClass.All.ToList().IndexOf(f.Class))
                .ThenBy(f => order.GetValueOrDefault(f.CausedBy, int.MaxValue))
                .ThenBy(f => f.Record, StringComparer.Ordinal)
                .ThenBy(f => f.Description, StringComparer.Ordinal),
        ];
    }

    /// <summary>
    /// What every check reads: the data, the files' own records and the records in id order.
    /// </summary>
    sealed record Context(GameDatabase Db, Origins Origins, List<GameRecord> Records)
    {
        /// <summary>
        /// The records each record id is named by, in any list.
        /// </summary>
        public Dictionary<string, List<(GameRecord From, string List)>> Incoming { get; } = IncomingOf(Records);

        /// <summary>
        /// A finding about <paramref name="r"/>, caused by <paramref name="by"/> (else the file defining the record).
        /// </summary>
        public Finding Make(FindingClass cls, GameRecord r, string? by, string description) =>
            new(cls, by ?? r.DefinedBy, r.StringId, Label(r), r.Type.ToString(), description);

        /// <summary>
        /// <paramref name="id"/> and its name, for descriptions.
        /// </summary>
        public string Named(string id) => Db.Find(id) is { } r ? $"{r.Type} {Label(r)} ({id})" : id;
    }

    /// <summary>
    /// A record's name; for a dialogue line or condition with only the editor's placeholder name, its text in quotes instead.
    /// </summary>
    static string Label(GameRecord r)
    {
        string name = r.Name.Trim();
        if (!Placeholder(r) || r.Type is not (FcsRecordType.DialogueLine or FcsRecordType.DialogAction)) return name;

        string text = r.GetString("text0").Trim();
        return text.Length > 0 ? $"\"{Short(text, 40)}\"" : name;
    }

    /// <summary>
    /// The list entries naming each record.
    /// </summary>
    static Dictionary<string, List<(GameRecord From, string List)>> IncomingOf(List<GameRecord> records)
    {
        var incoming = new Dictionary<string, List<(GameRecord, string)>>(StringComparer.Ordinal);
        foreach (var r in records)
        {
            foreach (string list in r.ReferenceLists)
            {
                foreach (var x in r.GetReferences(list))
                {
                    if (!incoming.TryGetValue(x.TargetStringId, out var from)) incoming[x.TargetStringId] = from = [];
                    from.Add((r, list));
                }
            }
        }
        return incoming;
    }

    /// <summary>
    /// Record types that hold save state or the engine's own bookkeeping, not authored content.
    /// </summary>
    static bool Authored(GameRecord r) => r.Type is not (FcsRecordType.Platoon or FcsRecordType.GamestateBuilding or FcsRecordType.GamestateCharacter
        or FcsRecordType.GamestateFaction or FcsRecordType.InventoryState or FcsRecordType.InventoryItemState or FcsRecordType.SavedState
        or FcsRecordType.State or FcsRecordType.TemporaryInfo or FcsRecordType.MedicalState or FcsRecordType.MedicalPartState
        or FcsRecordType.GamestateAi or FcsRecordType.Camera);

    /// <summary>
    /// <paramref name="text"/> on one line, cut to <paramref name="max"/> characters.
    /// </summary>
    static string Short(string text, int max = 70)
    {
        text = text.Replace('\n', ' ').Replace("\r", "", StringComparison.Ordinal);
        return text.Length > max ? text[..max] + "…" : text;
    }

    #endregion

    #region References

    /// <summary>
    /// List entries naming a record no loaded file defines.
    /// </summary>
    static IEnumerable<Finding> MissingReferences(Context c)
    {
        foreach (var r in c.Records.Where(Authored))
        {
            foreach (string list in r.ReferenceLists)
            {
                foreach (var x in r.GetReferences(list).Where(x => c.Db.Find(x.TargetStringId) is null))
                {
                    yield return c.Make(FindingClass.MissingReference, r, c.Origins.EntrySetBy(r.StringId, list, x.TargetStringId),
                        $"its '{list}' list names {x.TargetStringId}, which no loaded file defines.");
                }
            }
        }
    }

    /// <summary>
    /// Records a file changes that no file before it defines (the loader's own issue).
    /// </summary>
    static IEnumerable<Finding> ChangesOfUndefined(Context c)
    {
        foreach (var issue in c.Db.Issues.Where(i => i.Kind == GameDataIssueKind.ModifiedRecordNotFound && i.StringId is not null)
                     .OrderBy(i => i.StringId, StringComparer.Ordinal))
        {
            var r = c.Db.Find(issue.StringId!);
            yield return r is null
                ? new Finding(FindingClass.ChangeOfUndefined, issue.File, issue.StringId!, "", "", "changes a record no earlier file defines.")
                : c.Make(FindingClass.ChangeOfUndefined, r, issue.File,
                    $"{issue.File} changes this {r.Type}, which no earlier file defines; the game made it from the change alone.");
        }
    }

    #endregion

    #region Dialogue

    /// <summary>
    /// Dialogue lines nothing lists; the cause is the file that took the line out of its parent (or removed the parent), else the file that added it.
    /// </summary>
    static IEnumerable<Finding> OrphanLines(Context c)
    {
        var listedBy = c.Origins.LineEntries().ToLookup(x => x.Line, x => x.Parent);
        foreach (var r in c.Records.Where(r => r.Type == FcsRecordType.DialogueLine && !c.Incoming.ContainsKey(r.StringId)))
        {
            string text = Short(r.GetString("text0"));
            var parents = listedBy[r.StringId].Distinct().OrderBy(p => p, StringComparer.Ordinal).ToList();
            var removal = parents.Select(p => (Parent: p, By: c.Origins.EntryRemovedBy(p, "lines", r.StringId))).Where(x => x.By is not null).ToList();
            if (removal.Count > 0)
            {
                string? latest = c.Origins.Latest(removal.Select(x => x.By));
                var last = removal.First(x => x.By == latest);
                yield return c.Make(FindingClass.OrphanLine, r, last.By,
                    $"line '{text}' was taken out of {c.Named(last.Parent)} (or that record removed) by {last.By}; nothing else lists it.");
                continue;
            }

            yield return c.Make(FindingClass.OrphanLine, r, null, text.Length > 0
                ? $"line '{text}' is listed by no dialogue or line, so it is never said."
                : "an empty line listed by no dialogue or line.");
        }
    }

    /// <summary>
    /// Lines (and dialogues) with two conditions on the same test that no value can pass together.
    /// </summary>
    static IEnumerable<Finding> ContradictoryConditions(Context c)
    {
        foreach (var r in c.Records.Where(r => r.Type is FcsRecordType.DialogueLine or FcsRecordType.Dialogue))
        {
            var conditions = r.GetReferences("conditions")
                .Select(x => (Entry: x, Condition: c.Db.Find(x.TargetStringId)))
                .Where(x => x.Condition is not null)
                .ToList();
            foreach (var group in conditions.GroupBy(x => (Test: x.Condition!.GetInt("condition name"), Who: x.Condition!.GetInt("who"),
                         Tag: x.Condition!.GetInt("tag"))))
            {
                var tests = group.Select(x => (Compare: x.Condition!.GetInt("compare by"), Value: x.Entry.Values.Value0)).ToList();
                if (tests.Count < 2 || Satisfiable(tests)) continue;

                string by = c.Origins.Latest(group.SelectMany(x => new[]
                    { c.Origins.EntrySetBy(r.StringId, "conditions", x.Entry.TargetStringId), c.Origins.Last(x.Entry.TargetStringId, _ => true) }))
                    ?? r.DefinedBy;
                string what = string.Join(" and ", tests.Select(t => $"{Compare(t.Compare)} {t.Value}"));
                yield return c.Make(FindingClass.ContradictoryConditions, r, by,
                    $"condition {group.Key.Test} (who {group.Key.Who}, tag {group.Key.Tag}) must be {what} at once; '{Short(r.GetString("text0"), 50)}'.");
            }
        }
    }

    /// <summary>
    /// Whether some whole number passes every comparison (compare by 0 is ==, 1 is &lt;, 2 is &gt;; another value fails always).
    /// </summary>
    static bool Satisfiable(List<(int Compare, int Value)> tests)
    {
        long lo = long.MinValue, hi = long.MaxValue;
        long? equal = null;
        foreach (var (compare, value) in tests)
        {
            switch (compare)
            {
                case 0 when equal is { } e && e != value: return false;
                case 0: equal = value; break;
                case 1: hi = Math.Min(hi, value - 1L); break;
                case 2: lo = Math.Max(lo, value + 1L); break;
                default: return false;
            }
        }
        return lo <= hi && (equal is not { } q || (q >= lo && q <= hi));
    }

    /// <summary>
    /// The comparison's sign.
    /// </summary>
    static string Compare(int compare) => compare switch { 0 => "==", 1 => "<", 2 => ">", _ => $"(compare {compare})" };

    /// <summary>
    /// Lines one parent lists twice or more with the same text, conditions, filters and settings.
    /// </summary>
    static IEnumerable<Finding> DuplicateSiblings(Context c)
    {
        foreach (var parent in c.Records.Where(r => r.Type is FcsRecordType.Dialogue or FcsRecordType.DialogueLine))
        {
            var children = parent.GetReferences("lines").Select(x => c.Db.Find(x.TargetStringId)).OfType<GameRecord>().Distinct().ToList();
            foreach (var group in children.GroupBy(x => Signature(c, x)).Where(g => g.Key.Length > 0 && g.Count() > 1))
            {
                var copies = group.OrderBy(x => x.StringId, StringComparer.Ordinal).ToList();
                string? by = c.Origins.Latest(copies.Select(x => c.Origins.EntrySetBy(parent.StringId, "lines", x.StringId)));
                yield return c.Make(FindingClass.DuplicateSiblings, copies[^1], by,
                    $"{c.Named(parent.StringId)} lists {copies.Count} identical lines ({string.Join(", ", copies.Select(x => x.StringId))}): "
                    + $"'{Short(copies[0].GetString("text0"), 50)}'.");
            }
        }
    }

    /// <summary>
    /// What makes two lines the same: text, conditions with their values, every other list and every field; empty for a line without text.
    /// </summary>
    static string Signature(Context c, GameRecord line)
    {
        string text = line.GetString("text0").Trim();
        if (text.Length == 0) return "";

        var conditions = line.GetReferences("conditions").Select(x => c.Db.Find(x.TargetStringId) is { } d
                ? $"{d.GetInt("condition name")}/{d.GetInt("compare by")}/{d.GetInt("who")}/{d.GetInt("tag")}/{x.Values.Value0}"
                : x.TargetStringId)
            .Order(StringComparer.Ordinal);
        var lists = line.ReferenceLists.Where(l => l != "conditions").Order(StringComparer.Ordinal)
            .Select(l => l + ":" + string.Join(",", line.GetReferences(l).Select(x => $"{x.TargetStringId}{x.Values}").Order(StringComparer.Ordinal)));
        return string.Join("|", [text, string.Join(";", conditions), string.Join(";", lists), Fields(line)]);
    }

    #endregion

    #region Records

    /// <summary>
    /// Records of one content type with the same name and content; placeholders named after their type and empty records are passed over.
    /// </summary>
    static IEnumerable<Finding> IdenticalRecords(Context c)
    {
        var groups = c.Records
            .Where(r => Authored(r) && r.Type is not (FcsRecordType.DialogueLine or FcsRecordType.DialogAction or FcsRecordType.Dialogue))
            .Where(r => !Placeholder(r))
            .GroupBy(r => (r.Type, r.Name, Content: Fields(r) + "#" + Lists(r)))
            .Where(g => g.Count() > 1 && g.Key.Content.Length > 1);
        foreach (var group in groups)
        {
            var copies = group.OrderBy(r => r.StringId, StringComparer.Ordinal).ToList();
            string? by = c.Origins.Latest(copies.Select(r => (string?)r.DefinedBy));
            var named = copies.Where(r => c.Incoming.ContainsKey(r.StringId)).Select(r => r.StringId).ToList();
            yield return c.Make(FindingClass.IdenticalRecords, copies[^1], by,
                $"{copies.Count} {group.Key.Type} records named '{group.Key.Name.Trim()}' are identical: "
                + $"{string.Join(", ", copies.Select(r => $"{r.StringId} (from {r.DefinedBy})"))}; "
                + $"{(named.Count == 0 ? "none is used by another record" : $"used: {string.Join(", ", named)}")}.");
        }
    }

    /// <summary>
    /// A record named after its type (<c>SQUAD_TEMPLATE</c>, <c>CHARACTER12</c>) or with no name: an editor placeholder.
    /// </summary>
    static bool Placeholder(GameRecord r) => r.Name.Trim().Length == 0 || PlaceholderName().IsMatch(r.Name.Trim());

    /// <summary>
    /// Names in capitals and underscores, optionally followed by a number.
    /// </summary>
    [GeneratedRegex("^[A-Z_]+[0-9]*$")]
    private static partial Regex PlaceholderName();

    /// <summary>
    /// Every field of <paramref name="r"/>, in key order, as text.
    /// </summary>
    static string Fields(GameRecord r) => string.Join("|", new[]
    {
        string.Join(",", r.Ints.OrderBy(k => k.Key, StringComparer.Ordinal).Select(k => $"{k.Key}={k.Value}")),
        string.Join(",", r.Floats.OrderBy(k => k.Key, StringComparer.Ordinal).Select(k => $"{k.Key}={k.Value.ToString("R", CultureInfo.InvariantCulture)}")),
        string.Join(",", r.Bools.OrderBy(k => k.Key, StringComparer.Ordinal).Select(k => $"{k.Key}={k.Value}")),
        string.Join(",", r.Strings.OrderBy(k => k.Key, StringComparer.Ordinal).Select(k => $"{k.Key}={k.Value}")),
        string.Join(",", r.Filenames.OrderBy(k => k.Key, StringComparer.Ordinal).Select(k => $"{k.Key}={k.Value}")),
        string.Join(",", r.Vector3S.OrderBy(k => k.Key, StringComparer.Ordinal).Select(k => $"{k.Key}={k.Value}")),
        string.Join(",", r.Vector4S.OrderBy(k => k.Key, StringComparer.Ordinal).Select(k => $"{k.Key}={k.Value}")),
    }.Where(s => s.Length > 0));

    /// <summary>
    /// Every list entry of <paramref name="r"/>, in list and target order, as text.
    /// </summary>
    static string Lists(GameRecord r) => string.Join("|", r.ReferenceLists.Order(StringComparer.Ordinal)
        .Select(l => l + ":" + string.Join(",", r.GetReferences(l).Select(x => $"{x.TargetStringId}{x.Values}").Order(StringComparer.Ordinal))));

    /// <summary>
    /// Names that start or end with a space (dialogue lines and conditions, whose names nobody sees, are passed over).
    /// </summary>
    static IEnumerable<Finding> NameSpaces(Context c)
    {
        foreach (var r in c.Records.Where(r => Authored(r) && r.Type is not (FcsRecordType.DialogueLine or FcsRecordType.DialogAction)))
        {
            if (r.Name.Length == 0 || r.Name == r.Name.Trim()) continue;

            yield return c.Make(FindingClass.NameSpaces, r, c.Origins.NameSetBy(r.StringId, r.Name),
                $"the name '{r.Name}' has {(r.Name != r.Name.TrimStart() ? "a leading" : "a trailing")} space.");
        }
    }

    #endregion

    #region Typos

    /// <summary>
    /// Words of six letters or more that appear once in all the text and are one letter away from a word of six letters or more that appears at
    /// least 40 times (a plural, past tense or -er/-y form of it is passed over).
    /// </summary>
    static IEnumerable<Finding> Typos(Context c)
    {
        var texts = Texts(c).ToList();
        var counts = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var (_, _, text) in texts)
        {
            foreach (Match m in Word().Matches(text)) counts[m.Value.ToLowerInvariant()] = counts.GetValueOrDefault(m.Value.ToLowerInvariant()) + 1;
        }

        var suspects = Suspects(counts);
        foreach (var (r, key, text) in texts)
        {
            foreach (Match m in Word().Matches(text))
            {
                if (!suspects.TryGetValue(m.Value.ToLowerInvariant(), out string? common)) continue;

                yield return c.Make(FindingClass.Typo, r, c.Origins.StringSetBy(r.StringId, key, text),
                    $"'{m.Value}' in {key} (did you mean '{common}', used {counts[common]} times?): '…{Around(text, m.Index)}…'.");
            }
        }
    }

    /// <summary>
    /// Every shown text: dialogue text, descriptions, and the names and ranks players read.
    /// </summary>
    static IEnumerable<(GameRecord Record, string Key, string Text)> Texts(Context c)
    {
        foreach (var r in c.Records.Where(Authored))
        {
            foreach (var (key, value) in r.Strings.OrderBy(k => k.Key, StringComparer.Ordinal))
            {
                bool shown = key.StartsWith("text", StringComparison.Ordinal) || key is "description" or "unexplored name"
                    || key.StartsWith("rank", StringComparison.Ordinal) || key.StartsWith("negative rank", StringComparison.Ordinal);
                if (shown && value.Length > 0) yield return (r, key, value);
            }
        }
    }

    /// <summary>
    /// The rare words that look like a typo of a common one, with that word.
    /// </summary>
    static Dictionary<string, string> Suspects(Dictionary<string, int> counts)
    {
        var common = counts.Where(k => k.Value >= 40 && k.Key.Length >= 6).Select(k => k.Key).Order(StringComparer.Ordinal).ToList();
        var suspects = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var (word, count) in counts.OrderBy(k => k.Key, StringComparer.Ordinal))
        {
            if (count > 1 || word.Length < 6) continue;

            string? near = common.FirstOrDefault(w => w.Length >= word.Length - 1 && w.Length <= word.Length + 1 && OneEdit(word, w) && !Form(word, w));
            if (near is not null) suspects[word] = near;
        }
        return suspects;
    }

    /// <summary>
    /// Whether one word is the other with an s, d, r or y added (a plural, a tense, a comparative).
    /// </summary>
    static bool Form(string a, string b) => new[] { "s", "d", "r", "y" }.Any(e => a + e == b || b + e == a);

    /// <summary>
    /// Whether <paramref name="a"/> and <paramref name="b"/> differ by exactly one letter changed, added or left out.
    /// </summary>
    static bool OneEdit(string a, string b)
    {
        if (a == b) return false;
        if (a.Length == b.Length) return a.Zip(b).Count(p => p.First != p.Second) == 1;
        if (Math.Abs(a.Length - b.Length) != 1) return false;

        var (s, l) = a.Length < b.Length ? (a, b) : (b, a);
        int i = 0;
        while (i < s.Length && s[i] == l[i]) i++;
        return s.AsSpan(i).SequenceEqual(l.AsSpan(i + 1));
    }

    /// <summary>
    /// About 60 characters of <paramref name="text"/> around <paramref name="index"/>.
    /// </summary>
    static string Around(string text, int index)
    {
        int start = Math.Max(0, index - 25);
        return Short(text.Substring(start, Math.Min(60, text.Length - start)), 60);
    }

    /// <summary>
    /// A word of letters (an inner apostrophe ends it; one right after it is not taken).
    /// </summary>
    [GeneratedRegex(@"\b[A-Za-z][a-z]{3,}\b(?!')")]
    private static partial Regex Word();

    #endregion
}
