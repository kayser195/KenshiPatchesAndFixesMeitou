using System.Globalization;
using System.Text;
using KenshiPatchesAndFixesMeitou.Engine;
using KenshiPatchesAndFixesMeitou.Model;
using KenshiPatchesAndFixesMeitou.Settings;

namespace KenshiPatchesAndFixesMeitou.Troubleshoot;

/// <summary>
/// The troubleshooting helper's rules, without the Mods page: which units are suspected, which are off at a step, how an answer narrows them, and
/// the texts. The units are the headings that apply something under the player's saved toggles (in data order: UPK, Shidan, Crunk, each heading
/// at its first change set), weighed by their edits; once one heading is found, its change sets that apply, in data order. Each step turns off
/// the first part of the suspected range holding about half its edits. A set whose edits all have no effect (<see cref="NoEffect"/>) is never a
/// unit. "Gone" keeps that part, "still there" the rest. When the range is down to
/// one unit and no answer has yet said "gone", that unit is turned off alone first, to tell "this part" from "not this mod".
/// </summary>
public sealed class Bisect
{
    #region Data

    /// <summary>
    /// The data files the units come from.
    /// </summary>
    readonly DataFiles _files;

    /// <summary>
    /// The helper over <paramref name="files"/>.
    /// </summary>
    public Bisect(DataFiles files)
    {
        _files = files;
        Stamp = Fingerprint(files);
    }

    /// <summary>
    /// A fingerprint of the change sets and their sizes: a state started on other data is not continued.
    /// </summary>
    public string Stamp { get; }

    /// <summary>
    /// One suspected heading: its toggle, name and the change sets of it that apply under the saved toggles.
    /// </summary>
    public sealed record Heading(string Key, string Name, List<ChangeSet> Sets)
    {
        /// <summary>
        /// The edits of its change sets.
        /// </summary>
        public int Edits => Sets.Sum(s => s.Edits.Count);
    }

    /// <summary>
    /// The headings that apply something under <paramref name="saved"/>, in data order.
    /// </summary>
    public List<Heading> Headings(PatchSettings saved)
    {
        var headings = new List<Heading>();
        foreach (var file in _files.Sources)
        {
            foreach (var set in file.ChangeSets.Where(s => saved.Includes(s) && !NoEffect(s)))
            {
                if (PatchSettings.HeadingKey(set.Source, set.Category) is not { } key) continue;

                if (headings.Find(h => h.Key == key) is not { } heading)
                    headings.Add(heading = new Heading(key, $"{file.SourceName}: {set.Category}", []));
                heading.Sets.Add(set);
            }
        }
        return headings;
    }

    /// <summary>
    /// Whether every edit of <paramref name="set"/> changes nothing under MeitouClient (<see cref="Edit.NoEffect"/>): turning it off cannot make a
    /// problem go away, so the helper never spends a step on it (its heading still counts its other sets).
    /// </summary>
    public static bool NoEffect(ChangeSet set) => set.Edits.Count > 0 && set.Edits.All(e => e.NoEffect is not null);

    /// <summary>
    /// The change sets of heading <paramref name="key"/> that apply under <paramref name="saved"/>, in data order, that the helper turns off one by
    /// one: not a set another one of the heading requires (<see cref="ChangeSet.Requires"/>: the records a split group adds). Turned off alone, such
    /// a set would only make the sets needing it skip, so it stays on while the helper narrows down inside the heading; the heading toggle still
    /// turns it off with the rest.
    /// </summary>
    public List<ChangeSet> SetsOf(PatchSettings saved, string key)
    {
        var sets = Headings(saved).Find(h => h.Key == key)?.Sets ?? [];
        var required = sets.SelectMany(s => s.Requires ?? []).ToHashSet(StringComparer.Ordinal);
        return required.Count == 0 ? sets : [.. sets.Where(s => !required.Contains(s.Id))];
    }

    #endregion

    #region Steps

    /// <summary>
    /// A new state for settings <paramref name="current"/>, at its first step; null with <paramref name="why"/> when nothing applies.
    /// </summary>
    public TroubleshootState? Start(PatchSettings current, out string why)
    {
        why = "";
        var state = new TroubleshootState { Saved = current.Snapshot(), Stamp = Stamp };
        state.Hi = Headings(current).Count;
        if (state.Hi == 0)
        {
            why = "Nothing to troubleshoot: with your toggles no change set of this mod applies.";
            return null;
        }

        Prepare(state);
        return state;
    }

    /// <summary>
    /// Narrows <paramref name="state"/> by the answer to its step (<paramref name="gone"/>: the problem no longer happens) and prepares the next.
    /// </summary>
    public void Answer(TroubleshootState state, bool gone)
    {
        switch (state.Stage)
        {
            case TroubleshootState.Headings or TroubleshootState.Sets:
                Narrow(state, gone);
                break;
            case TroubleshootState.VerifyHeading when gone:
                EnterSets(state);
                break;
            case TroubleshootState.VerifyHeading:
                Finish(state, TroubleshootState.FoundNothing);
                break;
            case TroubleshootState.VerifySet:
                if (gone) FinishWithSet(state);
                else Finish(state, TroubleshootState.FoundHeading);
                break;
            default:
                return;
        }

        state.Step++;
        Prepare(state);
    }

    /// <summary>
    /// Keeps the half the answer points at: the part that was off when the problem went, else the part that stayed on.
    /// </summary>
    static void Narrow(TroubleshootState state, bool gone)
    {
        if (gone)
        {
            state.Hi = state.Mid;
            state.AnyGone = true;
        }
        else
        {
            state.Lo = state.Mid;
        }
    }

    /// <summary>
    /// Sets up the step <paramref name="state"/> is at: the split while more than one unit is suspected; else the heading's change sets (or the
    /// heading alone when no answer has said "gone"), or the change set found (or it alone, likewise).
    /// </summary>
    void Prepare(TroubleshootState state)
    {
        if (state.Stage is not (TroubleshootState.Headings or TroubleshootState.Sets)) return;

        if (state.Hi - state.Lo > 1)
        {
            state.Mid = Split(Weights(state), state.Lo, state.Hi);
            return;
        }

        state.Mid = state.Hi;
        if (state.Stage == TroubleshootState.Headings)
        {
            state.Heading = Headings(Saved(state))[state.Lo].Key;
            if (state.AnyGone) EnterSets(state);
            else state.Stage = TroubleshootState.VerifyHeading;
        }
        else if (state.AnyGone)
        {
            FinishWithSet(state);
        }
        else
        {
            state.Stage = TroubleshootState.VerifySet;
        }
    }

    /// <summary>
    /// Moves to the change sets of the heading found (known to hold the cause), prepared as a new range.
    /// </summary>
    void EnterSets(TroubleshootState state)
    {
        state.Stage = TroubleshootState.Sets;
        state.Lo = 0;
        state.Hi = SetsOf(Saved(state), state.Heading).Count;

        // With the heading's one set, that set is the cause: turning the heading off (all its sets) made the problem go.
        state.AnyGone = state.Hi == 1;
        Prepare(state);
    }

    /// <summary>
    /// Finishes with the one change set left.
    /// </summary>
    void FinishWithSet(TroubleshootState state)
    {
        state.Set = SetsOf(Saved(state), state.Heading)[state.Lo].Id;
        Finish(state, TroubleshootState.FoundSet);
    }

    /// <summary>
    /// Finishes with <paramref name="outcome"/>.
    /// </summary>
    static void Finish(TroubleshootState state, string outcome)
    {
        state.Stage = TroubleshootState.Finished;
        state.Outcome = outcome;
    }

    /// <summary>
    /// The edits of each unit of the state's stage.
    /// </summary>
    int[] Weights(TroubleshootState state) => state.Stage == TroubleshootState.Headings
        ? [.. Headings(Saved(state)).Select(h => h.Edits)]
        : [.. SetsOf(Saved(state), state.Heading).Select(s => s.Edits.Count)];

    /// <summary>
    /// The split point in (<paramref name="lo"/>, <paramref name="hi"/>): units from <paramref name="lo"/> to it hold as near half the range's
    /// edits as can be (the first such point on a tie).
    /// </summary>
    static int Split(int[] weights, int lo, int hi)
    {
        long total = 0;
        for (int i = lo; i < hi; i++) total += weights[i];

        int best = lo + 1;
        long bestGap = long.MaxValue;
        long sum = 0;
        for (int m = lo + 1; m < hi; m++)
        {
            sum += weights[m - 1];
            long gap = Math.Abs(2 * sum - total);
            if (gap >= bestGap) continue;

            best = m;
            bestGap = gap;
        }
        return best;
    }

    #endregion

    #region What a step turns off

    /// <summary>
    /// The settings the state saved (the player's own).
    /// </summary>
    public static PatchSettings Saved(TroubleshootState state) => PatchSettings.From(state.Saved);

    /// <summary>
    /// The toggles and preset the Mods page should hold for the state's step: the saved ones, less the headings off at a heading step. While the
    /// toggles differ from the saved ones the preset is Custom.
    /// </summary>
    public Dictionary<string, string> Values(TroubleshootState state)
    {
        var values = new Dictionary<string, string>(state.Saved, StringComparer.Ordinal);
        var off = HeadingsOff(state);
        foreach (string key in off) values[key] = "false";
        if (off.Count > 0) values[nameof(PatchSettings.Preset)] = Presets.Custom;
        return values;
    }

    /// <summary>
    /// The heading toggles the state's step turns off.
    /// </summary>
    public List<string> HeadingsOff(TroubleshootState state) => state.Stage switch
    {
        TroubleshootState.Headings => [.. Headings(Saved(state))[state.Lo..state.Mid].Select(h => h.Key)],
        TroubleshootState.VerifyHeading => [Headings(Saved(state))[state.Lo].Key],
        _ => [],
    };

    /// <summary>
    /// The change set ids the state's step turns off inside the heading found (the data phase reads these; the toggles cannot).
    /// </summary>
    public HashSet<string> SetsOff(TroubleshootState state)
    {
        var sets = state.Stage switch
        {
            TroubleshootState.Sets => SetsOf(Saved(state), state.Heading)[state.Lo..state.Mid],
            TroubleshootState.VerifySet => SetsOf(Saved(state), state.Heading)[state.Lo..(state.Lo + 1)],
            _ => [],
        };
        return [.. sets.Select(s => s.Id)];
    }

    #endregion

    #region Texts

    /// <summary>
    /// The status of <paramref name="state"/> for the Troubleshooting row (null: not running).
    /// </summary>
    public string Status(TroubleshootState? state)
    {
        if (state is null) return "Not running. Press Start to find which part of the mod causes a problem.";
        if (state.Stamp != Stamp) return "The mod's data changed since troubleshooting started: press Restore my settings and start again.";
        if (state.Done) return Result(state);

        return $"Step {state.Step}: {Doing(state)} This step turns off {Off(state)}. Restart the game (if you have not since the step was set), "
            + "test, then answer Still there or Gone.";
    }

    /// <summary>
    /// The finished state's result: the culprit's heading, its change sets and what they change.
    /// </summary>
    public string Result(TroubleshootState state)
    {
        var saved = Saved(state);
        var heading = Headings(saved).Find(h => h.Key == state.Heading);
        string name = heading?.Name ?? state.Heading;
        string restore = " Press Restore my settings to put your toggles back.";
        return state.Outcome switch
        {
            TroubleshootState.FoundSet => $"Found after {state.Step - 1} answers: heading {name}, change set {Describe(Find(state.Set))}{restore}",
            TroubleshootState.FoundHeading => $"Found heading {name}: turning it off removes the problem, but no single one of its {heading?.Sets.Count} "
                + $"change sets does alone (several together cause it{Shared(saved, state.Heading)}).{restore}",
            _ => "Turning off the last suspected heading alone did not help, and no step made the problem go: it is not caused by one heading "
                + $"of this mod (maybe several together, or another mod).{restore}",
        };
    }

    /// <summary>
    /// For a heading whose split groups share sets (the records they add, which other sets require and the helper never turns off alone): ", or
    /// a set the others need, never turned off alone: ..." naming them; else empty.
    /// </summary>
    string Shared(PatchSettings saved, string key)
    {
        var sets = Headings(saved).Find(h => h.Key == key)?.Sets ?? [];
        var required = sets.Where(s => sets.Any(o => o.Requires?.Contains(s.Id) == true)).Select(s => s.Id).ToList();
        return required.Count == 0 ? "" : $", or a set the others need, which the helper never turns off alone: {string.Join(", ", required)}";
    }

    /// <summary>
    /// What the state's step is narrowing.
    /// </summary>
    string Doing(TroubleshootState state)
    {
        var saved = Saved(state);
        return state.Stage switch
        {
            TroubleshootState.Headings => $"finding the heading: {Count(state.Hi - state.Lo, "heading")} suspected "
                + $"({Number(Headings(saved)[state.Lo..state.Hi].Sum(h => h.Edits))} edits).",
            TroubleshootState.VerifyHeading => $"checking {Headings(saved)[state.Lo].Name} alone.",
            TroubleshootState.Sets => $"inside {Name(saved, state.Heading)}: {Count(state.Hi - state.Lo, "change set")} suspected.",
            _ => $"checking one change set of {Name(saved, state.Heading)} alone.",
        };
    }

    /// <summary>
    /// What the state's step turns off, in words.
    /// </summary>
    string Off(TroubleshootState state)
    {
        var saved = Saved(state);
        if (state.Stage is TroubleshootState.Headings or TroubleshootState.VerifyHeading)
        {
            var heads = Headings(saved).Where(h => HeadingsOff(state).Contains(h.Key)).ToList();
            return $"{string.Join(", ", heads.Select(h => h.Name))} ({Number(heads.Sum(h => h.Edits))} edits)";
        }

        var sets = SetsOf(saved, state.Heading).Where(s => SetsOff(state).Contains(s.Id)).ToList();
        return sets.Count == 1
            ? $"change set {sets[0].Id}"
            : $"{sets.Count} of its change sets ({Number(sets.Sum(s => s.Edits.Count))} edits), from {sets[0].Id} to {sets[^1].Id}";
    }

    /// <summary>
    /// A change set: its id, description and up to 12 of its edits in words.
    /// </summary>
    public static string Describe(ChangeSet? set)
    {
        if (set is null) return "(no longer in the data)";

        var text = new StringBuilder($"{set.Id} ({set.Kind}): {set.Description} Changes: ");
        text.Append(string.Join("; ", set.Edits.Take(12).Select(EditText)));
        if (set.Edits.Count > 12) text.Append($"; and {set.Edits.Count - 12} more edits");
        return text.Append('.').ToString();
    }

    /// <summary>
    /// One edit in words: the record, then what changes.
    /// </summary>
    static string EditText(Edit e)
    {
        string record = $"{e.RecordType} '{e.RecordName.Trim()}'";
        return e.Op switch
        {
            EditOps.Field => $"{record} {e.Field} {RecordValues.Text(e.Expected)} -> {RecordValues.Text(e.New)}",
            EditOps.Reference => $"{record} {e.List} {(e.New.State == States.Removed ? "loses" : "gains or changes")} {e.TargetName ?? e.Target}",
            EditOps.AddRecord => $"adds {record}",
            EditOps.RemoveRecord => $"removes {record}",
            EditOps.Rename => $"{record} renamed to {RecordValues.Text(e.New)}",
            _ => $"{record} {e.Op}",
        };
    }

    /// <summary>
    /// The change set of <paramref name="id"/>, or null.
    /// </summary>
    public ChangeSet? Find(string id) => _files.Sources.SelectMany(f => f.ChangeSets).FirstOrDefault(s => s.Id == id);

    /// <summary>
    /// The name of heading <paramref name="key"/> under <paramref name="saved"/>.
    /// </summary>
    string Name(PatchSettings saved, string key) => Headings(saved).Find(h => h.Key == key)?.Name ?? key;

    /// <summary>
    /// "1 heading", "3 headings".
    /// </summary>
    static string Count(int n, string what) => n == 1 ? $"1 {what}" : $"{n} {what}s";

    /// <summary>
    /// A number with thousands separators.
    /// </summary>
    static string Number(int n) => n.ToString("N0", CultureInfo.InvariantCulture);

    /// <summary>
    /// The fingerprint of the data: each change set's id and edit count.
    /// </summary>
    static string Fingerprint(DataFiles files)
    {
        ulong hash = 14695981039346656037;
        foreach (var set in files.Sources.SelectMany(f => f.ChangeSets))
        {
            foreach (char c in $"{set.Id}|{set.Edits.Count};") hash = (hash ^ c) * 1099511628211;
        }
        return hash.ToString("x16", CultureInfo.InvariantCulture);
    }

    #endregion
}
