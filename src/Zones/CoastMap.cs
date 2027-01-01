using HarmonyLib;
using Meitou.Content;
using Meitou.Data.Ogre;
using Meitou.Data.World;

namespace KenshiPatchesAndFixesMeitou.Zones;

/// <summary>
/// Replaces the base game's weather zone map with this mod's <c>zones/KpafZones.tga</c> so coastal land no longer falls into the NONE zone.
/// Stands aside when another mod provides its own <c>areasmap.tga</c>, or when anything fails.
/// </summary>
static class CoastMap
{
    const string MapName = "areasmap.tga";
    const string ResourceGroup = "Overlaymaps";

    static string s_modFolder = "";
    static Action<string> s_log = _ => { };
    static int s_logged;

    /// <summary>
    /// Patches <see cref="WeatherAreas.Load(GameInstall)"/> to swap in <c>zones/KpafZones.tga</c> when only the base game's map is in play.
    /// </summary>
    public static void Install(Harmony harmony, string modFolder, Action<string> log)
    {
        s_modFolder = modFolder;
        s_log = log;
        s_logged = 0;

        var target = AccessTools.DeclaredMethod(typeof(WeatherAreas), nameof(WeatherAreas.Load), [typeof(GameInstall)]);
        harmony.Patch(target, postfix: new HarmonyMethod(typeof(CoastMap), nameof(AfterLoad)));
    }

    static void AfterLoad(GameInstall install, ref WeatherAreas __result)
    {
        try
        {
            string? resolved = GameResources.Find(install, MapName, ResourceGroup);
            if (resolved is not null && !UnderBaseData(install, resolved))
            {
                LogOnce($"accurate zones: kept {resolved}, another mod provides its own {MapName}.");
                return;
            }

            string path = Path.Combine(s_modFolder, "zones", "KpafZones.tga");
            __result = WeatherAreas.FromTga(File.ReadAllBytes(path));
            LogOnce($"accurate zones: loaded {path}.");
        }
        catch (Exception e)
        {
            string message = e.Message.ReplaceLineEndings(" ");
            LogOnce($"accurate zones: left the game's map ({e.GetType().Name}: {message}).");
        }
    }

    /// <summary>
    /// Whether <paramref name="resolved"/> lies inside <c>&lt;install.Root&gt;/data</c>.
    /// </summary>
    static bool UnderBaseData(GameInstall install, string resolved)
    {
        string dataDir = Path.TrimEndingDirectorySeparator(Path.GetFullPath(Path.Combine(install.Root, "data"))) + Path.DirectorySeparatorChar;
        string full = Path.GetFullPath(resolved, install.Root);
        return full.StartsWith(dataDir, StringComparison.OrdinalIgnoreCase);
    }

    static void LogOnce(string line)
    {
        if (Interlocked.Exchange(ref s_logged, 1) == 0) s_log(line);
    }
}
