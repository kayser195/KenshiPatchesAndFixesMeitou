using KenshiPatchesAndFixesMeitou.Engine;
using KenshiPatchesAndFixesMeitou.Model;

namespace KenshiPatchesAndFixesMeitou.Settings;

/// <summary>
/// The presets of <see cref="PatchSettings.Preset"/> and the value each gives every toggle. Every source is on in each. The kinds: Fixes only keeps
/// fixes, Balanced fixes and quality of life, Everything all three. A heading is on when it holds a change set of a kind the preset keeps (read from
/// the data, so a heading of balance changes only is off in Fixes only and Balanced, as it would apply nothing); Shidan's NPC gear is off in both
/// whatever its kinds. Everything turns every heading on.
/// </summary>
public sealed class Presets
{
    #region Names

    /// <summary>
    /// Bug fixes only.
    /// </summary>
    public const string FixesOnly = "Fixes only";

    /// <summary>
    /// Fixes and quality of life, no balance changes.
    /// </summary>
    public const string Balanced = "Balanced";

    /// <summary>
    /// Every change (the default).
    /// </summary>
    public const string Everything = "Everything";

    /// <summary>
    /// The toggles as the player set them.
    /// </summary>
    public const string Custom = "Custom";

    /// <summary>
    /// Every preset's name.
    /// </summary>
    public static readonly IReadOnlySet<string> All = new HashSet<string>(StringComparer.Ordinal) { FixesOnly, Balanced, Everything, Custom };

    #endregion

    #region Values

    /// <summary>
    /// The kinds of change each heading's change sets have, by toggle key.
    /// </summary>
    readonly Dictionary<string, HashSet<string>> _kinds = new(StringComparer.Ordinal);

    /// <summary>
    /// The presets for <paramref name="files"/>' headings.
    /// </summary>
    public Presets(DataFiles files)
    {
        foreach (var set in files.Sources.SelectMany(f => f.ChangeSets))
        {
            if (PatchSettings.HeadingKey(set.Source, set.Category) is not { } key) continue;

            if (!_kinds.TryGetValue(key, out var kinds)) _kinds[key] = kinds = new HashSet<string>(StringComparer.Ordinal);
            kinds.Add(set.Kind);
        }
    }

    /// <summary>
    /// The value <paramref name="preset"/> gives the toggle <paramref name="toggle"/> (Custom: the default, every toggle on).
    /// </summary>
    public bool Value(Toggle toggle, string preset)
    {
        if (preset is Everything or Custom || toggle.Scope == ToggleScope.Source) return true;
        if (toggle.Scope == ToggleScope.Kind) return Keeps(preset, toggle.Name);
        if (toggle.Key == nameof(PatchSettings.ShidanNpcGear)) return false;

        return _kinds.TryGetValue(toggle.Key, out var kinds) && kinds.Any(k => Keeps(preset, k));
    }

    /// <summary>
    /// Whether <paramref name="settings"/>' toggles all hold <paramref name="preset"/>'s values.
    /// </summary>
    public bool Matches(PatchSettings settings, string preset) =>
        preset != Custom && PatchSettings.Toggles.All(t => settings.Get(t.Key) == Value(t, preset));

    /// <summary>
    /// Whether <paramref name="preset"/> keeps changes of <paramref name="kind"/>.
    /// </summary>
    static bool Keeps(string preset, string kind) => kind switch
    {
        Kinds.Fix => true,
        Kinds.Qol => preset != FixesOnly,
        _ => false,
    };

    #endregion
}
