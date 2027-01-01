using HarmonyLib;
using KenshiPatchesAndFixesMeitou.Engine;
using KenshiPatchesAndFixesMeitou.Lamps;
using KenshiPatchesAndFixesMeitou.Settings;
using KenshiPatchesAndFixesMeitou.Troubleshoot;
using KenshiPatchesAndFixesMeitou.Ui;
using KenshiPatchesAndFixesMeitou.Zones;
using Meitou.Modding;

namespace KenshiPatchesAndFixesMeitou;

/// <summary>
/// Unofficial Patches for Kenshi, Shidan's Tweaks &amp; Fixes and Crunk Tweak Compilation as one MeitouClient code mod. Their record changes live
/// in <c>data/*.json</c> (generated from the original .mod files by <c>tools/DataGen</c>) and are applied in the data phase, each change set all or
/// nothing and only where the merged data still holds the base game's value (<see cref="PatchEngine"/>); where the originals disagree,
/// <c>conflicts.json</c> holds the decision. The race rules (<see cref="RuleEngine"/>) run in the late pass and make the explicit edits they cover
/// instead. The Mods page has the toggles, a preset that sets them (<see cref="PresetSync"/>) and the
/// troubleshooting helper (<see cref="Troubleshooter"/>).
/// </summary>
public sealed class PatchesMod : IMod, IModDataPhase
{
    #region Data phase

    /// <summary>
    /// The data files this start's data phase loaded, for the page (null when it did not run).
    /// </summary>
    static DataFiles? s_files;

    /// <summary>
    /// What this start's data phase did, for the "This start" row and the helper (null when it did not run).
    /// </summary>
    static Summary? s_summary;

    /// <summary>
    /// The settings and helper plan the first pass followed, for the late pass (null when it did not run).
    /// </summary>
    static (PatchSettings Settings, TroubleshootPlan Plan, List<HeldEdit> Held)? s_late;

    /// <summary>
    /// Applies the data files' change sets under the saved toggles (and the troubleshooting step, if one is set), and warns about loaded originals.
    /// </summary>
    public void EditData(ModDataContext context)
    {
        var (settings, from) = SavedSettings.Read(context.Id, context.Log);
        foreach (string file in OriginalMods.Warned([.. context.Data.Files], settings)) context.Log(OriginalMods.Warning(file));
        context.Log(from is null ? "no meitou.user.json found: default settings (everything on)." : $"settings read from {from}.");

        var files = DataFiles.Load(context.Folder, context.Log);
        context.Log($"data: {string.Join(", ", files.Sources.Select(f => $"{f.Source} ({f.ChangeSets.Count} change sets)"))}; "
            + $"{files.Conflicts.Conflicts.Count} conflicts, {files.Conflicts.Conflicts.Count(c => c.Decision.Trim().Length > 0)} decided.");
        var engine = new PatchEngine(context, settings, context.Log, holdRuleEdits: !RuleEngine.OriginalsLoaded(context.Data));
        s_summary = engine.Run(files);
        s_files = files;
        s_late = (settings, engine.Plan, engine.Held);
        PatchGame(context, settings);
    }

    /// <summary>
    /// The fixes that are code, not record changes, each on its own: one that does not fit this MeitouClient is left out with a log line. In the
    /// data phase, as the zone map is read and the world's shaders are made before <see cref="Initialize"/>.
    /// </summary>
    static void PatchGame(ModDataContext context, PatchSettings settings)
    {
        if (s_patched) return;

        s_patched = true;
        if (settings.LampWalls) Try("walls block lamp light", harmony => LampWalls.Install(harmony, context.Log));
        if (settings.CoastZones) Try("accurate zones", harmony => CoastMap.Install(harmony, context.Folder, context.Log));

        void Try(string name, Action<Harmony> install)
        {
            var harmony = new Harmony($"{context.Id}.{name}");
            try
            {
                install(harmony);
            }
            catch (Exception e)
            {
                harmony.UnpatchAll(harmony.Id);
                context.Log($"{name}: left out, it does not fit this MeitouClient: {e.Message}");
            }
        }
    }

    /// <summary>
    /// Whether <see cref="PatchGame"/> ran: once a start, however often the data phase does.
    /// </summary>
    static bool s_patched;

    /// <summary>
    /// Runs the race rules on the data every mod's first pass made, under the same settings and helper step, and queues the held explicit edits
    /// no rule makes. Without it (a game without the late pass) the held edits would be lost, so the first pass holds them only when this runs.
    /// </summary>
    public void EditLateData(ModDataContext context)
    {
        if (s_files is not { } files || s_summary is not { } summary || s_late is not var (settings, plan, held)) return;

        new RuleEngine(context, settings, plan, context.Log).Run(files, summary, held);
    }

    #endregion

    #region Page

    /// <summary>
    /// The toggles, the preset, the troubleshooting helper and their notices on the Mods page, and the original-mod notice (also the page's
    /// Warning row).
    /// </summary>
    public void Initialize(ModContext context)
    {
        var settings = new PatchSettings();
        settings.Shown.Loaded = [.. context.Data.Files];
        var group = context.AddSettings(settings);
        var files = s_files ?? DataFiles.Load(context.Folder, context.Log);
        var writer = new SettingWriter(group);
        var presets = new PresetSync(settings, new Presets(files), writer);
        presets.Reconcile();

        var helper = new Troubleshooter(group, settings, new Bisect(files), writer, s_summary, context.Log);
        var originals = new OriginalMods(context.Data.Files, settings);
        ModFrame? last = null;
        settings.Shown.Start = () => Tell(context, last, helper.Start());
        settings.Shown.Answer = gone => Tell(context, last, helper.Answer(gone));
        settings.Shown.Restore = () => Tell(context, last, helper.Restore());
        settings.Shown.Show = () => Tell(context, last, helper.Show());
        helper.Refresh();

        context.AddFrame(frame =>
        {
            last = frame;
            originals.Frame(frame);
            helper.Frame(frame);
        });
        group.Changed += setting => Changed(context, last, writer, presets, helper, setting);
    }

    /// <summary>
    /// One setting the player changed: the preset's or toggle's notice, with the helper's warning while a step waits.
    /// </summary>
    static void Changed(ModContext context, ModFrame? frame, SettingWriter writer, PresetSync presets, Troubleshooter helper, ModSetting setting)
    {
        if (writer.Applying) return;

        string? notice = presets.Changed(setting);
        if (helper.HandChange(setting) is { } warning) notice = notice is null ? warning : notice + " " + warning;
        helper.Refresh();
        Tell(context, frame, notice);
    }

    /// <summary>
    /// Shows <paramref name="text"/> on the notice line in a world and logs it (the title screen has no notice line).
    /// </summary>
    static void Tell(ModContext context, ModFrame? frame, string? text)
    {
        if (text is null) return;

        context.Log(text);
        if (frame is not null && !frame.TitleOpen) frame.Notify(text);
    }

    #endregion
}
