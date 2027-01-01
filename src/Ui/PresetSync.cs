using KenshiPatchesAndFixesMeitou.Settings;
using Meitou.Modding;

namespace KenshiPatchesAndFixesMeitou.Ui;

/// <summary>
/// Keeps <see cref="PatchSettings.Preset"/> and the toggles in step on the Mods page: choosing a preset sets every toggle to its value
/// (<see cref="Presets"/>), so the page always shows what is in force; changing a toggle by hand makes the preset Custom.
/// </summary>
public sealed class PresetSync(PatchSettings settings, Presets presets, SettingWriter writer)
{
    /// <summary>
    /// The line the notices end with.
    /// </summary>
    const string Restart = " Takes effect at the next game start.";

    /// <summary>
    /// Makes the preset Custom when the saved toggles no longer match it (saved before presets existed, or the file edited). A preset saved by
    /// an earlier version, whose toggles hold that version's values (before 0.2.2 every source row on; before 0.3.0 no rows for its new mods, so on), is the player's choice of preset: its toggles are set
    /// to the preset's values now (the small mods' rows by kind) and it stays that preset. That changes nothing applied: a small mod's row the
    /// preset turns off holds only sets of a kind the preset's kind toggles already turned off. Custom is never touched.
    /// </summary>
    public void Reconcile()
    {
        if (settings.Preset == Presets.Custom || presets.Matches(settings, settings.Preset)) return;

        if (presets.MatchesEarlier(settings, settings.Preset))
        {
            string preset = settings.Preset;
            writer.Quietly(() =>
            {
                foreach (var toggle in PatchSettings.Toggles) writer.Set(toggle.Key, presets.Value(toggle, preset));
            });
            return;
        }

        writer.Quietly(() => writer.Set(nameof(PatchSettings.Preset), Presets.Custom));
    }

    /// <summary>
    /// Follows one setting the player changed; returns the notice, or null for a setting that is neither the preset nor a toggle.
    /// </summary>
    public string? Changed(ModSetting setting)
    {
        if (setting.Key == nameof(PatchSettings.Preset)) return Apply(settings.Preset);
        if (!PatchSettings.Toggles.Any(t => t.Key == setting.Key)) return null;
        if (settings.Preset == Presets.Custom) return setting.Label + ":" + Restart;

        writer.Quietly(() => writer.Set(nameof(PatchSettings.Preset), Presets.Custom));
        return $"{setting.Label}: preset is now Custom.{Restart}";
    }

    /// <summary>
    /// Sets every toggle to <paramref name="preset"/>'s value (Custom leaves them); returns the notice.
    /// </summary>
    string Apply(string preset)
    {
        if (preset == Presets.Custom) return "Preset Custom: the toggles stay as they are, and are listed below.";

        writer.Quietly(() =>
        {
            foreach (var toggle in PatchSettings.Toggles) writer.Set(toggle.Key, presets.Value(toggle, preset));
        });
        return $"Preset {preset}: every toggle is set: {settings.Toggled()}{Restart}";
    }
}
