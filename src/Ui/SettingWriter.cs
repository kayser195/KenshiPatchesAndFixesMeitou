using Meitou.Modding;

namespace KenshiPatchesAndFixesMeitou.Ui;

/// <summary>
/// Sets the mod's settings through the Mods page's group (<c>ModSetting.Set</c>), so the page shows them and the game keeps them in
/// <c>meitou.user.json</c>; while it does, <see cref="Applying"/> tells the change handlers the change is the mod's, not the player's.
/// Interface thread only, as the page is.
/// </summary>
public sealed class SettingWriter(ModSettingsGroup group)
{
    /// <summary>
    /// Whether the mod is setting values itself.
    /// </summary>
    public bool Applying { get; private set; }

    /// <summary>
    /// Runs <paramref name="write"/> with <see cref="Applying"/> set.
    /// </summary>
    public void Quietly(Action write)
    {
        bool was = Applying;
        Applying = true;
        try
        {
            write();
        }
        finally
        {
            Applying = was;
        }
    }

    /// <summary>
    /// Sets setting <paramref name="key"/> to <paramref name="value"/> unless it holds it already.
    /// </summary>
    public void Set(string key, object value)
    {
        var setting = group.Settings.First(s => s.Key == key);
        if (!Equals(setting.Get(), value)) setting.Set(value);
    }

    /// <summary>
    /// Sets each setting of <paramref name="values"/> from its kept text (<c>true</c>, a preset's name, a state), quietly.
    /// </summary>
    public void SetAll(IReadOnlyDictionary<string, string> values) => Quietly(() =>
    {
        foreach (var (key, text) in values)
        {
            if (group.Settings.FirstOrDefault(s => s.Key == key) is not { } setting) continue;

            object value = setting.Kind == ModSettingKind.Switch && bool.TryParse(text, out bool on) ? on : text;
            Set(key, value);
        }
    });
}
