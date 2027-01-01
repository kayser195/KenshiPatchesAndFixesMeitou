using System.Reflection;
using System.Text.Json;
using Meitou.Modding;

namespace KenshiPatchesAndFixesMeitou.Settings;

/// <summary>
/// The player's saved <see cref="PatchSettings"/>, read straight from <c>meitou.user.json</c> for the data phase, which runs before
/// <c>AddSettings</c> is allowed (docs/modding.md "Data phase": no saved settings are offered there). As MeitouBetterBuilding's reader: the game
/// keeps them under <c>modSettings</c>, mod id, then the property's name, as invariant text (<c>true</c>); a default is not kept. The file is
/// looked for where the game looks: the working folder, then the game's own folder.
/// </summary>
public static class SavedSettings
{
    /// <summary>
    /// The game's settings file name.
    /// </summary>
    const string FileName = "meitou.user.json";

    /// <summary>
    /// The settings with the saved values of mod <paramref name="modId"/> laid over the defaults, and the file they came from (null when none
    /// was found, which leaves the defaults).
    /// </summary>
    public static (PatchSettings Settings, string? File) Read(string modId, Action<string> log)
    {
        if (Find() is not { } file) return (new PatchSettings(), null);

        return (ReadFrom(file, modId, log), file);
    }

    /// <summary>
    /// The settings with the saved values of <paramref name="file"/> laid over the defaults; the defaults alone when it is unreadable (logged).
    /// </summary>
    public static PatchSettings ReadFrom(string file, string modId, Action<string> log)
    {
        var settings = new PatchSettings();
        try
        {
            using var json = JsonDocument.Parse(File.ReadAllText(file));
            if (Saved(json.RootElement, modId) is { } saved) Apply(settings, saved);
        }
        catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException)
        {
            log($"could not read {file} ({e.Message}); the data phase uses the default settings.");
        }
        return settings;
    }

    /// <summary>
    /// The settings file, or null when there is none: in Meitou's data folder, wherever the game was started from, else beside the game.
    /// </summary>
    static string? Find() =>
        new[] { Meitou.Content.DataFolder.Root, Directory.GetCurrentDirectory(), AppContext.BaseDirectory }
            .Select(folder => Path.Combine(folder, FileName))
            .FirstOrDefault(File.Exists);

    /// <summary>
    /// The mod's object under <c>modSettings</c>, or null when it has none.
    /// </summary>
    static JsonElement? Saved(JsonElement root, string modId)
    {
        if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty("modSettings", out var all)) return null;
        if (all.ValueKind != JsonValueKind.Object || !all.TryGetProperty(modId, out var mine)) return null;

        return mine.ValueKind == JsonValueKind.Object ? mine : null;
    }

    /// <summary>
    /// Sets each saved value on its marked property, as the game does: a bool that does not parse, a list value that is not one of its options
    /// and a text longer than its row allows are passed over. The read-only rows ignore what they are given.
    /// </summary>
    static void Apply(PatchSettings settings, JsonElement saved)
    {
        foreach (var property in typeof(PatchSettings).GetProperties())
        {
            if (property.GetCustomAttribute<SettingAttribute>() is not { } about || !property.CanWrite) continue;
            if (!saved.TryGetProperty(property.Name, out var value) || value.ValueKind != JsonValueKind.String) continue;

            if (Parse(property.PropertyType, value.GetString() ?? "", about) is { } parsed) property.SetValue(settings, parsed);
        }
    }

    /// <summary>
    /// The saved text as a value of <paramref name="type"/>, or null when the game would not take it.
    /// </summary>
    static object? Parse(Type type, string text, SettingAttribute about)
    {
        if (type == typeof(bool)) return bool.TryParse(text, out bool on) ? on : null;
        if (type != typeof(string)) return null;
        if (about.Options.Length > 0) return about.Options.Contains(text) ? text : null;

        int max = about.MaxLength == 0 ? ModSetting.DefaultTextLength : about.MaxLength;
        return text.Length <= max ? text : null;
    }
}
