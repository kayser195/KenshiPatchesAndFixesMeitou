using KenshiPatchesAndFixesMeitou.Engine;
using KenshiPatchesAndFixesMeitou.Model;
using KenshiPatchesAndFixesMeitou.Settings;
using KenshiPatchesAndFixesMeitou.Troubleshoot;
using Meitou.Modding;

namespace KenshiPatchesAndFixesMeitou.Ui;

/// <summary>
/// The troubleshooting helper on the Mods page: Start saves the toggles (in the hidden state setting, and as the backup preset
/// <see cref="Backup"/>, which the page's Restore defaults keeps) and sets the first step's toggles; each answer narrows (<see cref="Bisect"/>) and
/// sets the next step's; Restore puts the saved toggles back exactly. Every change goes through the page's settings, so the game writes the state
/// and the toggles to <c>meitou.user.json</c> together. An answer is taken only once a start has run the step (<see cref="Summary.Step"/>), and
/// nothing is changed on a joined player's game (the host's toggles must be every client's for mod parity). Interface thread only.
/// </summary>
public sealed class Troubleshooter(ModSettingsGroup group, PatchSettings settings, Bisect bisect, SettingWriter writer, Summary? thisStart,
    Action<string> log)
{
    #region Fields

    /// <summary>
    /// The name of the preset that keeps the saved toggles as a backup.
    /// </summary>
    public const string Backup = "Before troubleshooting";

    /// <summary>
    /// What every step's notice ends with.
    /// </summary>
    const string Next = " Restart the game, test, then answer Still there or Gone on the Mods page.";

    /// <summary>
    /// The interface's last frame, null before the first.
    /// </summary>
    ModFrame? _frame;

    /// <summary>
    /// Whether the running step has been told in this world.
    /// </summary>
    bool _told;

    #endregion

    #region Buttons

    /// <summary>
    /// Saves the toggles and sets the first step; returns the notice.
    /// </summary>
    public string Start()
    {
        if (Refused() is { } refused) return refused;
        if (settings.State is not null) return "Troubleshooting is already running: answer, or press Restore my settings.";

        var state = bisect.Start(settings, out string why);
        if (state is null) return why;

        bool backedUp = group.SavePreset(Backup);
        Write(state);
        string backup = backedUp ? "" : " (the backup preset could not be saved: 64 presets exist)";
        return $"Troubleshooting started: your toggles are saved{backup}. Step 1 turns off {Off(state)}.{Next}{Multiplayer()}";
    }

    /// <summary>
    /// Takes the answer to the running step (<paramref name="gone"/>: the problem no longer happens) and sets the next; returns the notice.
    /// </summary>
    public string Answer(bool gone)
    {
        if (Refused() is { } refused) return refused;
        if (settings.State is not { Done: false } state) return "Troubleshooting is not waiting for an answer.";
        if (state.Stamp != bisect.Stamp) return bisect.Status(state);
        if (thisStart?.Step != state.Step) return $"Restart the game first: this start did not run step {state.Step}, so there is nothing to answer yet.";

        var next = state.Copy();
        bisect.Answer(next, gone);
        Write(next);
        if (next.Done) return "Troubleshooting finished: " + bisect.Result(next);

        return $"Step {next.Step} turns off {Off(next)}.{Next}{Multiplayer()}";
    }

    /// <summary>
    /// Puts back the toggles and preset saved at Start (from the state, else from the backup preset) and ends the helper; returns the notice.
    /// </summary>
    public string Restore()
    {
        if (Refused() is { } refused) return refused;

        if (settings.State is { } state) writer.SetAll(state.Saved);
        else if (group.Presets.Contains(Backup)) writer.Quietly(() => group.ApplyPreset(Backup));
        else return "Nothing to restore: troubleshooting is not running.";

        writer.Quietly(() => writer.Set(nameof(PatchSettings.TroubleshootState), ""));
        group.DeletePreset(Backup);
        Refresh();
        return "Your settings are restored and troubleshooting has ended. Takes effect at the next game start.";
    }

    /// <summary>
    /// Writes the status and this start's counts to the log; returns the short notice.
    /// </summary>
    public string Show()
    {
        Refresh();
        log("troubleshooting: " + settings.Shown.Status);
        log("this start: " + settings.Shown.ThisStart);
        if (settings.State is { Outcome: TroubleshootState.FoundSet } state)
            log("culprit's edits: " + Bisect.Describe(FindSet(state.Set)));
        return "Troubleshooting status written to the log: " + settings.Shown.Status;
    }

    #endregion

    #region Page

    /// <summary>
    /// The warning for a toggle or the preset the player changed while a step waits (the next step sets the toggles again), or null.
    /// </summary>
    public string? HandChange(ModSetting setting)
    {
        if (settings.State is not { Done: false }) return null;
        if (setting.Key != nameof(PatchSettings.Preset) && !PatchSettings.Toggles.Any(t => t.Key == setting.Key)) return null;

        return "Troubleshooting is running: the next answer sets the toggles again. Press Restore my settings to stop.";
    }

    /// <summary>
    /// Sets the read-only rows' texts.
    /// </summary>
    public void Refresh()
    {
        settings.Shown.HasBackup = group.Presets.Contains(Backup);
        settings.Shown.Status = bisect.Status(settings.State);
        settings.Shown.ThisStart = thisStart?.Status() ?? "The data phase did not run at this start: nothing was applied.";
    }

    /// <summary>
    /// Once a frame: keeps the view, keeps Restore offered while the backup exists, and tells a waiting step once per world.
    /// </summary>
    public void Frame(ModFrame frame)
    {
        _frame = frame;
        settings.Shown.HasBackup = group.Presets.Contains(Backup);
        if (frame.TitleOpen)
        {
            _told = false;
            return;
        }

        if (_told || settings.State is not { Done: false } state) return;

        _told = true;
        frame.Notify(thisStart?.Step == state.Step
            ? $"Troubleshooting step {state.Step} is running: test, then answer on the Mods page (Settings, Mods)."
            : $"Troubleshooting step {state.Step} is set for the next start: restart the game first.");
    }

    #endregion

    #region Steps

    /// <summary>
    /// Writes the state and its step's toggles through the page, quietly, then refreshes the rows.
    /// </summary>
    void Write(TroubleshootState state)
    {
        var values = state.Done ? state.Saved : bisect.Values(state);
        writer.SetAll(values);
        writer.Quietly(() => writer.Set(nameof(PatchSettings.TroubleshootState), state.Encode()));
        Refresh();
    }

    /// <summary>
    /// What the state's step turns off, short.
    /// </summary>
    string Off(TroubleshootState state)
    {
        var heads = bisect.HeadingsOff(state);
        int sets = bisect.SetsOff(state).Count;
        return heads.Count > 0 ? $"{heads.Count} heading(s)" : $"{sets} change set(s) inside one heading";
    }

    /// <summary>
    /// Why the helper refuses to change settings: on a joined player's game (seat other than the host's 0), the host's toggles decide.
    /// </summary>
    string? Refused() => _frame is { TitleOpen: false } frame && frame.Snapshot.Viewer.SeatId != 0
        ? "Troubleshooting runs on the host (or in single player) only: a joined player needs the host's toggles, or is refused for mod parity."
        : null;

    /// <summary>
    /// The multiplayer reminder when other players are in the session.
    /// </summary>
    string Multiplayer() => _frame is { TitleOpen: false } frame && frame.Snapshot.Players.Count > 1
        ? " Multiplayer: every client needs the same toggles as the host, or is refused when joining."
        : "";

    /// <summary>
    /// The change set of <paramref name="id"/> among the data's, or null.
    /// </summary>
    ChangeSet? FindSet(string id) => bisect.Find(id);

    #endregion
}
