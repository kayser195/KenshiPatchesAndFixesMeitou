using KenshiPatchesAndFixesMeitou.Engine;
using KenshiPatchesAndFixesMeitou.Settings;

namespace KenshiPatchesAndFixesMeitou.Troubleshoot;

/// <summary>
/// What the troubleshooting helper means for one start's data phase: the player's own toggles (to tell the sets the helper switched off from those
/// the player did), the change sets it turns off inside a heading (the toggles reach only whole headings), and the step this start runs.
/// </summary>
public sealed record TroubleshootPlan(PatchSettings Original, IReadOnlySet<string> SetsOff, int Step)
{
    /// <summary>
    /// The plan of <paramref name="settings"/>' saved helper state over <paramref name="files"/>: none (the settings as they are, step 0) when
    /// the helper is not running, or was started on other data (logged).
    /// </summary>
    public static TroubleshootPlan For(PatchSettings settings, DataFiles files, Action<string> log)
    {
        if (settings.State is not { } state) return new TroubleshootPlan(settings, new HashSet<string>(), 0);

        var bisect = new Bisect(files);
        if (state.Stamp != bisect.Stamp)
        {
            log("troubleshooting was started on other data: its step is not run (press Restore my settings on the Mods page).");
            return new TroubleshootPlan(settings, new HashSet<string>(), 0);
        }

        log($"troubleshooting step {state.Step}: {bisect.Status(state)}");
        return new TroubleshootPlan(Bisect.Saved(state), bisect.SetsOff(state), state.Step);
    }
}
