using System.Text.Json;
using KenshiPatchesAndFixesMeitou.Settings;
using KenshiPatchesAndFixesMeitou.Troubleshoot;

namespace EngineTests;

/// <summary>
/// 0.2.3: settings files written by the 0.2.2 page (fixtures/settings-022, made by running 0.2.2's own page code: each preset, Custom with the old
/// "Hard labor uses strength" row on and off, Everything with that row turned off, and a troubleshooting run at step 2). The row is now "Bigger
/// mine storage" under the same key, so each file must load with the same preset and every toggle as 0.2.2 showed it.
/// </summary>
static partial class PageScenarios
{
    static string Fixtures => Path.GetFullPath(Path.Combine(Harness.ModFolder, "../../../tests/EngineTests/fixtures/settings-022"));

    sealed record Fixture(string Name, Dictionary<string, string> Kept, Dictionary<string, Dictionary<string, string>> Saved,
        Dictionary<string, string> Toggles022, string File);

    static Fixture Load022(string name)
    {
        string path = Path.Combine(Fixtures, name + ".json");
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        var root = doc.RootElement;
        var kept = root.GetProperty("modSettings").GetProperty(ModId).Deserialize<Dictionary<string, string>>()!;
        var presets = root.GetProperty("presets").Deserialize<Dictionary<string, Dictionary<string, string>>>()!;
        var toggles = root.GetProperty("toggles022").Deserialize<Dictionary<string, string>>()!;
        return new Fixture(name, kept, presets, toggles, path);
    }

    static bool SameValues(Dictionary<string, string> a, Dictionary<string, string> b) =>
        Known(a).Count == Known(b).Count && Known(a).All(x => b.TryGetValue(x.Key, out string? v) && v == x.Value);

    /// <summary>
    /// The values of the rows 0.2.2 had (the rows 0.3.0 added follow the preset, or are on under Custom).
    /// </summary>
    static Dictionary<string, string> Known(Dictionary<string, string> values) =>
        values.Where(x => !Presets.AddedIn030.Contains(x.Key)).ToDictionary(x => x.Key, x => x.Value);

    static void Saved022(Checks t)
    {
        foreach (var (name, hardLabor) in new[] { ("preset-fixes-only", false), ("preset-balanced", false), ("preset-everything", true),
            ("custom-hardlabor-on", true), ("custom-hardlabor-off", false), ("everything-then-hardlabor-off", false) })
        {
            var f = Load022(name);
            var page = new Page(f.Kept, f.Saved.Count > 0 ? f.Saved : null);
            var diff = f.Toggles022.Where(x => page.Toggles().GetValueOrDefault(x.Key) != x.Value).Select(x => $"{x.Key} {x.Value}->{page.Toggles().GetValueOrDefault(x.Key)}");
            t.That(page.Settings.Preset == f.Toggles022["Preset"] && SameValues(page.Toggles(), f.Toggles022) && page.Settings.HardLaborStrength == hardLabor,
                $"{name}: loads as {f.Toggles022["Preset"]}, every toggle as 0.2.2 showed it, Bigger mine storage {(hardLabor ? "on" : "off")}",
                string.Join(", ", diff.Take(5)));
            var dataPhase = SavedSettings.ReadFrom(f.File, ModId, page.Log.Add);
            t.That(SameValues(dataPhase.Snapshot(), f.Toggles022) && page.Log.Count == 0, $"{name}: the data phase reads the same values, no log line",
                string.Join(" | ", page.Log));
            var restarted = page.Restart(out var again, out _);
            t.That(restarted.Settings.Preset == f.Toggles022["Preset"] && SameValues(again.Snapshot(), f.Toggles022), $"{name}: still the same after a restart");
        }
    }

    static void Troubleshoot022(Checks t)
    {
        var f = Load022("troubleshooting-step2");
        var before = Load022("preset-balanced").Toggles022;
        var page = new Page(f.Kept, f.Saved);
        t.That(page.Settings.State is { Step: 2 }, "the 0.2.2 state loads (step 2)");
        t.That(page.Settings.TroubleshootStatus.Contains("data changed", StringComparison.Ordinal),
            "the helper sees the data changed (hardlabor.json) and asks to restore", page.Settings.TroubleshootStatus);
        var log = new List<string>();
        var dataPhase = SavedSettings.ReadFrom(f.File, ModId, log.Add);
        var plan = TroubleshootPlan.For(dataPhase, Files.Value, log.Add);
        t.That(log.Any(l => l.Contains("started on other data", StringComparison.Ordinal)) && plan.Step == 0,
            "the data phase runs no step of it and logs why", string.Join(" | ", log));
        page.Helper.Restore();
        t.That(page.Settings.State is null && SameValues(page.Toggles(), before), "Restore gives back the Balanced settings saved before troubleshooting",
            string.Join(", ", before.Where(x => page.Toggles().GetValueOrDefault(x.Key) != x.Value).Select(x => x.Key).Take(5)));
    }
}
