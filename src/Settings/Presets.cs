using KenshiPatchesAndFixesMeitou.Engine;
using KenshiPatchesAndFixesMeitou.Model;

namespace KenshiPatchesAndFixesMeitou.Settings;

/// <summary>
/// The presets of <see cref="PatchSettings.Preset"/> and the value each gives every toggle. Every source is on in each. The kinds: Fixes only keeps
/// fixes, Balanced fixes and quality of life, Everything all three. A heading is on when it holds a change set of a kind the preset keeps (read from
/// the data, so a heading of balance changes only is off in Fixes only and Balanced, as it would apply nothing); Shidan's NPC gear is off in both
/// whatever its kinds. Everything turns every heading on. Since 0.2.2 a source toggle follows its kinds the same way: on when the source holds a
/// change set of a kind the preset keeps. The compilations, this mod's own fixes and the race rules hold fixes, so they stay on in every preset;
/// each small mod holds one kind (<see cref="SmallModKinds"/>), so its row is on only in the presets that keep that kind (in 0.2.1 every source
/// row was on in every preset and only the kind toggles held the small mods back).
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
    /// The rows 0.3.0 added.
    /// </summary>
    public static readonly IReadOnlySet<string> AddedIn030 = new HashSet<string>(StringComparer.Ordinal)
    {
        nameof(PatchSettings.NobleHunterShoes), nameof(PatchSettings.NobleHunterSquads), nameof(PatchSettings.TradeRoutes),
        nameof(PatchSettings.FoodForEveryone), nameof(PatchSettings.BackpackDistribution),
        nameof(PatchSettings.GorilloFur), nameof(PatchSettings.CoastZones), nameof(PatchSettings.LampWalls),
    };

    /// <summary>
    /// The kinds of change each heading's and each source's change sets have, by toggle key.
    /// </summary>
    readonly Dictionary<string, HashSet<string>> _kinds = new(StringComparer.Ordinal);

    /// <summary>
    /// The presets for <paramref name="files"/>' headings.
    /// </summary>
    public Presets(DataFiles files)
    {
        foreach (var set in files.Sources.SelectMany(f => f.ChangeSets))
        {
            if (PatchSettings.HeadingKey(set.Source, set.Category) is { } heading) Add(heading, set.Kind);
            if (PatchSettings.SourceKey(set.Source) is { } source) Add(source, set.Kind);
        }
    }

    /// <summary>
    /// Records that toggle <paramref name="key"/> switches a change set of <paramref name="kind"/>.
    /// </summary>
    void Add(string key, string kind)
    {
        if (!_kinds.TryGetValue(key, out var kinds)) _kinds[key] = kinds = new HashSet<string>(StringComparer.Ordinal);
        kinds.Add(kind);
    }

    /// <summary>
    /// The value <paramref name="preset"/> gives the toggle <paramref name="toggle"/> (Custom: the default, every toggle on).
    /// </summary>
    public bool Value(Toggle toggle, string preset)
    {
        if (preset is Everything or Custom) return true;
        if (toggle.Scope == ToggleScope.Kind) return Keeps(preset, toggle.Name);
        if (toggle.Key == nameof(PatchSettings.ShidanNpcGear)) return false;
        // A source with no change set loaded (its data file missing) is left on, as before 0.2.2.
        if (toggle.Scope == ToggleScope.Source && !_kinds.ContainsKey(toggle.Key)) return true;

        return _kinds.TryGetValue(toggle.Key, out var kinds) && kinds.Any(k => Keeps(preset, k));
    }

    /// <summary>
    /// The value 0.2.1 and earlier gave the toggle: every source on in every preset, the rest as <see cref="Value"/>.
    /// </summary>
    bool EarlierValue(Toggle toggle, string preset) => toggle.Scope == ToggleScope.Source || Value(toggle, preset);

    /// <summary>
    /// Whether <paramref name="settings"/>' toggles all hold <paramref name="preset"/>'s values.
    /// </summary>
    public bool Matches(PatchSettings settings, string preset) =>
        preset != Custom && PatchSettings.Toggles.All(t => settings.Get(t.Key) == Value(t, preset));

    /// <summary>
    /// Whether <paramref name="settings"/>' toggles all hold the values an earlier version gave <paramref name="preset"/>, which the page brings up
    /// to date instead of making it Custom: 0.2.1 and earlier (<see cref="EarlierValue"/>), or 0.2.3 and earlier, whose file lacks the rows 0.3.0
    /// added, so they hold their default, on.
    /// </summary>
    public bool MatchesEarlier(PatchSettings settings, string preset) =>
        preset != Custom && (PatchSettings.Toggles.All(t => settings.Get(t.Key) == EarlierValue(t, preset))
            || PatchSettings.Toggles.All(t => settings.Get(t.Key) == (AddedIn030.Contains(t.Key) || Value(t, preset))));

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
