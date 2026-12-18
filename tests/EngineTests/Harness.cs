using System.Reflection;
using KenshiPatchesAndFixesMeitou.Engine;
using KenshiPatchesAndFixesMeitou.Model;
using KenshiPatchesAndFixesMeitou.Settings;
using Meitou.Content;
using Meitou.Data;
using Meitou.Data.Fcs;
using Meitou.Modding;

namespace EngineTests;

/// <summary>
/// One data phase run: the log, the summary, the files it ran on, the merged database, the merge check's answer, and the changes each pass queued
/// (the first pass's explicit edits, the late pass's race rules).
/// </summary>
sealed record RunResult(List<string> Log, Summary Summary, DataFiles Files, GameDatabase Data, string? Problem, List<FcsRecord> First,
    List<FcsRecord> Late)
{
    /// <summary>
    /// The change records both passes queued.
    /// </summary>
    public int Changes => First.Count + Late.Count;
}

/// <summary>
/// Runs the mod's data phase as the game does (docs/modding.md "Data phase"; MeitouClient <c>ModHost.TryEditData</c>): a <see cref="ModDataContext"/>
/// over the merged data, the pass, then the queued changes copied, checked and merged as a data file listed after every other; then the late pass
/// (<c>IModDataPhase.EditLateData</c>: the race rules) the same way on a new context over the merged result.
/// </summary>
static class Harness
{
    /// <summary>
    /// The built mod folder (data/, conflicts.json, meitou.json).
    /// </summary>
    public static readonly string ModFolder = Metadata("ModFolder");

    /// <summary>
    /// The mod's file name in the merge, as ModHost names it.
    /// </summary>
    public const string FileName = "KenshiPatchesAndFixesMeitou.mod";

    /// <summary>
    /// The base game's merged records (gamedata.base and the three official .mod files), loaded fresh.
    /// </summary>
    public static GameDatabase BaseGame() => GameDatabase.Load(LoadOrder.BaseGame(GameInstall.Locate() ?? throw new InvalidOperationException(
        "Kenshi not found: set KENSHI_PATH")));

    /// <summary>
    /// Runs the pass on <paramref name="db"/> with <paramref name="settings"/> (default: everything on) and, when given, another conflict file,
    /// then merges its changes into <paramref name="db"/>; then the late pass. Without <paramref name="rules"/>, the mod as it was before the race
    /// rules: every explicit edit in the first pass, no late pass.
    /// </summary>
    public static RunResult Run(GameDatabase db, PatchSettings? settings = null, Action<DataFiles>? adjust = null, bool rules = true)
    {
        var log = new List<string>();
        settings ??= new PatchSettings();
        var files = DataFiles.Load(ModFolder, log.Add);
        adjust?.Invoke(files);

        var context = Context(db);
        var engine = new PatchEngine(context, settings, log.Add, holdRuleEdits: rules && !RuleEngine.OriginalsLoaded(db));
        var summary = engine.Run(files);
        var first = Merge(context, db, out string? problem);
        if (problem is not null || !rules) return new RunResult(log, summary, files, db, problem, first, []);

        var late = Context(db);
        new RuleEngine(late, settings, engine.Plan, log.Add).Run(files, summary, engine.Held);
        var lateChanges = Merge(late, db, out problem);
        return new RunResult(log, summary, files, db, problem, first, lateChanges);
    }

    /// <summary>
    /// A data phase context over <paramref name="db"/>, as ModHost makes one per pass.
    /// </summary>
    static ModDataContext Context(GameDatabase db)
    {
        var info = new ModInfo("KenshiPatchesAndFixesMeitou", Path.Combine(ModFolder, FileName), ModSource.Local);
        return new ModDataContext(info, CodeModManifest.Read(Path.Combine(ModFolder, "meitou.json")), db);
    }

    /// <summary>
    /// Closes <paramref name="context"/>, copies and checks its changes, and merges them unless the check names a problem.
    /// </summary>
    static List<FcsRecord> Merge(ModDataContext context, GameDatabase db, out string? problem)
    {
        context.Open = false;
        var changes = ModDataChanges.Snapshot(context.Changes);
        problem = ModDataChanges.Problem(changes);
        if (problem is null)
        {
            foreach (var change in changes) db.Change(change, FileName);
        }
        return changes;
    }

    /// <summary>
    /// Merges a hand-made change into <paramref name="db"/> as another mod loaded before this one would.
    /// </summary>
    public static void OtherMod(GameDatabase db, FcsRecord change) => db.Change(change, "OtherMod.mod");

    /// <summary>
    /// An assembly metadata value the project wrote.
    /// </summary>
    static string Metadata(string key) =>
        typeof(Harness).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>().First(a => a.Key == key).Value!;
}

/// <summary>
/// Checks of merged data against the data files.
/// </summary>
static class Verify
{
    /// <summary>
    /// Every edit of every set with <paramref name="outcome"/> whose merged value is not <paramref name="expectNew"/>'s side (the new value, else
    /// the base game's), with the set id and why. Edits left out by decisions are not checked here (another source's version, or the base
    /// game's, holds there: <c>Scenarios.Decisions</c> checks them).
    /// </summary>
    public static List<string> Sets(RunResult run, Outcome outcome, bool expectNew)
    {
        var bad = new List<string>();
        var left = run.Summary.LeftOutByDecision.ToHashSet();
        var current = new CurrentData(run.Data);
        foreach (var set in run.Files.Sources.SelectMany(f => f.ChangeSets).Where(s => run.Summary.Outcomes[s.Id] == outcome))
        {
            foreach (var edit in set.Edits)
            {
                if (left.Contains(edit.Id)) continue;

                bool wantNew = expectNew;
                var want = wantNew ? edit.New : edit.Expected;
                var have = current.Of(edit);
                if (!RecordValues.Same(have, want)) bad.Add($"{set.Id} {edit.Id}: merged {RecordValues.Text(have)}, want {RecordValues.Text(want)}");
                else if (wantNew && edit.Op == EditOps.AddRecord) bad.AddRange(Content(run.Data, edit));
            }
        }
        return bad;
    }

    /// <summary>
    /// The differences between an added record's merged content and its data.
    /// </summary>
    static IEnumerable<string> Content(GameDatabase db, Edit edit)
    {
        var record = db.Find(edit.Record)!;
        if (record.Type.ToString() != edit.RecordType) yield return $"{edit.Id}: type {record.Type}, want {edit.RecordType}";
        if (record.Name != edit.RecordName) yield return $"{edit.Id}: name '{record.Name}', want '{edit.RecordName}'";

        foreach (var f in edit.Content!.Fields)
        {
            var have = RecordValues.Field(record, f.FieldType, f.Field);
            var want = new ValueState { State = States.Value, Value = f.Value };
            if (!RecordValues.Same(have, want)) yield return $"{edit.Id} field {f.Field}: {RecordValues.Text(have)}, want {RecordValues.Text(want)}";
        }

        foreach (var r in edit.Content.References)
        {
            var have = RecordValues.Reference(record, r.List, r.Target);
            var want = new ValueState { State = States.Value, Values = r.Values };
            if (!RecordValues.Same(have, want)) yield return $"{edit.Id} {r.List} {r.Target}: {RecordValues.Text(have)}, want {RecordValues.Text(want)}";
        }
    }

    /// <summary>
    /// The data issues the merge recorded against this mod's file.
    /// </summary>
    public static List<string> Issues(RunResult run) =>
        [.. run.Data.Issues.Where(i => i.File == Harness.FileName && i.IsProblem).Select(i => i.ToString())];
}
