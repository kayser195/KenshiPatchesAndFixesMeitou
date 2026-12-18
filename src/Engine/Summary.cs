using System.Globalization;
using System.Text;
using KenshiPatchesAndFixesMeitou.Model;

namespace KenshiPatchesAndFixesMeitou.Engine;

/// <summary>
/// What became of one change set.
/// </summary>
public enum Outcome
{
    /// <summary>
    /// Its edits were queued (some may have been left out by a decision).
    /// </summary>
    Applied,

    /// <summary>
    /// The data already held every new value (the original mod is loaded, or another source made the same change).
    /// </summary>
    AlreadyPresent,

    /// <summary>
    /// Its source, kind or heading is switched off.
    /// </summary>
    Off,

    /// <summary>
    /// An edit is in a conflict without a decision (or decided <c>skip</c>).
    /// </summary>
    Undecided,

    /// <summary>
    /// Every edit was left out by decisions choosing another version.
    /// </summary>
    DecidedAway,

    /// <summary>
    /// A value differs from both the base game's and the new one: another mod changed it.
    /// </summary>
    Changed,

    /// <summary>
    /// A record it adds already exists (the original mod is loaded).
    /// </summary>
    Exists,

    /// <summary>
    /// Switched off by the troubleshooting helper: the player's own toggles have it on.
    /// </summary>
    OffByHelper,

    /// <summary>
    /// Every edit is made by a race rule instead (<see cref="Summary.ReplacedByRule"/>), so it follows that rule's toggle.
    /// </summary>
    Replaced,

    /// <summary>
    /// A race rule did nothing: an original source mod is loaded, which makes its own edits.
    /// </summary>
    OriginalLoaded,

    /// <summary>
    /// Skipped: a change set it requires (<see cref="ChangeSet.Requires"/>, the records it names) did not apply.
    /// </summary>
    NeedsSet,

    /// <summary>
    /// Left out: a standalone mod in the load order makes every edit of it itself (<see cref="ChangeSet.ProvidedBy"/>), so applying it too would
    /// make the same content twice under two ids.
    /// </summary>
    Provided,
}

/// <summary>
/// The pass's results: each change set's outcome by source and heading, the edits left out by decisions, and the skip lines.
/// </summary>
public sealed class Summary
{
    /// <summary>
    /// Each change set's outcome, by id.
    /// </summary>
    public Dictionary<string, Outcome> Outcomes { get; } = new(StringComparer.Ordinal);

    /// <summary>
    /// The edits left out by a decision, by edit id.
    /// </summary>
    public List<string> LeftOutByDecision { get; } = [];

    /// <summary>
    /// The explicit edits a race rule makes instead, by edit id, with the rule's change set id.
    /// </summary>
    public Dictionary<string, string> ReplacedByRule { get; } = new(StringComparer.Ordinal);

    /// <summary>
    /// The troubleshooting step this start ran (0: none).
    /// </summary>
    public int Step { get; set; }

    /// <summary>
    /// The counts by source, heading and outcome.
    /// </summary>
    readonly SortedDictionary<(string Source, string Category), int[]> _counts = new();

    /// <summary>
    /// The edits of the change sets of each outcome.
    /// </summary>
    readonly int[] _edits = new int[Enum.GetValues<Outcome>().Length];

    /// <summary>
    /// The edits counted for each change set.
    /// </summary>
    readonly Dictionary<string, int> _setEdits = new(StringComparer.Ordinal);

    /// <summary>
    /// Records a change set's outcome, counting its edits.
    /// </summary>
    public void Add(ChangeSet set, Outcome outcome) => Add(set, outcome, set.Edits.Count);

    /// <summary>
    /// Records a change set's outcome with <paramref name="edits"/> edits (a race rule's: the entries it added).
    /// </summary>
    public void Add(ChangeSet set, Outcome outcome, int edits)
    {
        Outcomes[set.Id] = outcome;
        _setEdits[set.Id] = edits;
        _edits[(int)outcome] += edits;
        if (!_counts.TryGetValue((set.Source, set.Category), out int[]? counts))
            _counts[(set.Source, set.Category)] = counts = new int[Enum.GetValues<Outcome>().Length];
        counts[(int)outcome]++;
    }

    /// <summary>
    /// Moves an already recorded change set to <paramref name="outcome"/> (the late pass's: a set whose edits the race rules make).
    /// </summary>
    public void Reclassify(ChangeSet set, Outcome outcome)
    {
        if (!Outcomes.TryGetValue(set.Id, out var old) || old == outcome) return;

        int edits = _setEdits[set.Id];
        var counts = _counts[(set.Source, set.Category)];
        counts[(int)old]--;
        counts[(int)outcome]++;
        _edits[(int)old] -= edits;
        _edits[(int)outcome] += edits;
        Outcomes[set.Id] = outcome;
    }

    /// <summary>
    /// How many change sets had <paramref name="outcome"/>.
    /// </summary>
    public int Count(Outcome outcome) => Outcomes.Values.Count(o => o == outcome);

    /// <summary>
    /// How many edits the change sets of <paramref name="outcome"/> hold.
    /// </summary>
    public int Edits(Outcome outcome) => _edits[(int)outcome];

    /// <summary>
    /// The "This start" row: change sets and edits applied, already present, skipped, switched off by the helper and by the player, and the step.
    /// </summary>
    public string Status()
    {
        Outcome[] skipped = [Outcome.Undecided, Outcome.DecidedAway, Outcome.Changed, Outcome.Exists, Outcome.OriginalLoaded, Outcome.NeedsSet];
        string Part(string what, params Outcome[] outcomes) =>
            string.Create(CultureInfo.InvariantCulture, $"{what} {outcomes.Sum(Count):N0} ({outcomes.Sum(Edits):N0} edits)");

        string step = Step > 0 ? $"; troubleshooting step {Step}" : "";
        return string.Join("; ", Part("applied", Outcome.Applied), Part("already present", Outcome.AlreadyPresent), Part("skipped", skipped),
            Part("switched off by the troubleshooting helper", Outcome.OffByHelper), Part("switched off by you", Outcome.Off),
            Part("made by the race rules instead", Outcome.Replaced), Part("provided by a mod in your load order", Outcome.Provided)) + step + ".";
    }

    /// <summary>
    /// The summary lines: a total, then one line per source and heading.
    /// </summary>
    public IEnumerable<string> Lines()
    {
        yield return $"{Outcomes.Count} change sets: {Counts(Enum.GetValues<Outcome>().Select(o => Count(o)).ToArray())}; "
            + $"{LeftOutByDecision.Count} edits left out by decisions{(ReplacedByRule.Count > 0 ? $", {ReplacedByRule.Count} made by the race rules instead" : "")}.";
        foreach (var ((source, category), counts) in _counts) yield return $"  {source} / {category}: {Counts(counts)}";
    }

    /// <summary>
    /// The non-zero counts as text.
    /// </summary>
    static string Counts(int[] counts)
    {
        var text = new StringBuilder();
        foreach (var outcome in Enum.GetValues<Outcome>())
        {
            if (counts[(int)outcome] == 0) continue;

            if (text.Length > 0) text.Append(", ");
            text.Append(counts[(int)outcome]).Append(' ').Append(Name(outcome));
        }
        return text.Length == 0 ? "none" : text.ToString();
    }

    /// <summary>
    /// An outcome's name in the log.
    /// </summary>
    public static string Name(Outcome outcome) => outcome switch
    {
        Outcome.Applied => "applied",
        Outcome.AlreadyPresent => "already present",
        Outcome.Off => "switched off",
        Outcome.Undecided => "skipped: undecided conflict",
        Outcome.DecidedAway => "left out by decisions",
        Outcome.Changed => "skipped: changed by another mod",
        Outcome.Exists => "skipped: added record exists",
        Outcome.OffByHelper => "switched off by the troubleshooting helper",
        Outcome.Replaced => "made by the race rules instead",
        Outcome.NeedsSet => "skipped: a set it needs did not apply",
        Outcome.Provided => "provided by a mod in your load order",
        _ => "skipped: an original mod is loaded",
    };
}
