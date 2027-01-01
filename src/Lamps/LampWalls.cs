using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using HarmonyLib;
using Meitou.Game.Rendering.Gpu;
using Meitou.Game.Rendering.Gpu.Shaders;
using Meitou.Game.Rendering.Objects;
using Meitou.Game.Rendering.Sky;

namespace KenshiPatchesAndFixesMeitou.Lamps;

/// <summary>
/// "Walls block lamp light" (0.3.0): without the client's traced lamp shadows a lamp lights everything in its reach, through walls and floors. The
/// client's lighting text already knows how to read a lamp's picture of what stands in its way, made by ray tracing on the graphics card; this fix
/// makes that picture on the processor, from the buildings' own meshes, and has the cheap form of the lookup (one per lamp) read it. With the traced
/// shadows on, this stands aside. Anything that goes wrong turns only this fix off, and the lamps are the client's again.
/// </summary>
static partial class LampWalls
{
    static Action<string> s_log = _ => { };
    static LampTiles? s_tiles;
    static bool s_off, s_checked;

    /// <summary>
    /// The client's stand-in texture for no lamp pictures.
    /// </summary>
    [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "_noTiles")]
    public static extern ref GpuTexture EmptyTiles(WorldLamps lamps);

    /// <summary>
    /// Patches the client; called in the data phase, before the world's shaders are made.
    /// </summary>
    public static void Install(Harmony harmony, Action<string> log)
    {
        s_log = log;
        HarmonyMethod Mine(string name) => new(typeof(LampWalls), name);
        harmony.Patch(AccessTools.DeclaredMethod(typeof(WorldLamps), "FillLampRows"), postfix: Mine(nameof(AfterRows)));
        harmony.Patch(AccessTools.DeclaredMethod(typeof(WorldLamps), "Dispose"), prefix: Mine(nameof(BeforeDispose)));
        harmony.Patch(AccessTools.DeclaredMethod(typeof(GlslProgramCompiler), "CompileNativeStage"), prefix: Mine(nameof(BeforeStage)));
        harmony.Patch(AccessTools.DeclaredMethod(typeof(GlslProgramCompiler), "PrecompileBatch"), prefix: Mine(nameof(BeforeBatch)));
        harmony.Patch(AccessTools.DeclaredMethod(typeof(GlslProgramCompiler), "Compile"), prefix: Mine(nameof(BeforeProgram)));
    }

    #region Lighting text

    /// <summary>
    /// The choice in the lighting text: no lookup in the shaders without the probes, else the tiles' (group <c>tiles</c>: their functions).
    /// </summary>
    [GeneratedRegex(@"#if (?<lean>defined\(LIGHTING_NO_PROBES\) \|\| defined\(LIGHTING_LEAN\))\s*\n\s*#define LAMP_VISIBILITY\((?<args>[^)]*)\) 1\.0\s*\n"
        + @"\s*#else(?<tiles>[\s\S]*?)#define LAMP_VISIBILITY\([^)]*\) (?<look>lampTileVisibility\([^\n]*\))\s*\n\s*#endif")]
    private static partial Regex Choice();

    /// <summary>
    /// The lighting text with the lookup in every shader, its cheap form in those that had none; any other text, and one done already, unchanged.
    /// </summary>
    internal static string Edit(string text)
    {
        if (!text.Contains("defined(LIGHTING_NO_PROBES) || defined(LIGHTING_LEAN)", StringComparison.Ordinal)) return text;

        // Lamps marked in column 5 (AfterRows) only: with the traced shadows on, these shaders keep the client's text's meaning.
        return Choice().Replace(text, m => $"""
            #if {m.Groups["lean"].Value}
            #define LAMP_TILE_CHEAP
            #endif
            {m.Groups["tiles"].Value}
            #if {m.Groups["lean"].Value}
            #define LAMP_VISIBILITY({m.Groups["args"].Value}) (texelFetch(uLightData, ivec2(5, lamp), 0).z > 0.5 ? {m.Groups["look"].Value} : 1.0)
            #else
            #define LAMP_VISIBILITY({m.Groups["args"].Value}) {m.Groups["look"].Value}
            #endif
            """.ReplaceLineEndings("\n"), 1);
    }

    static void BeforeStage(ref string glsl) => glsl = Edit(glsl);

    static void BeforeProgram(ref string vertexGlsl, ref string fragmentGlsl) => (vertexGlsl, fragmentGlsl) = (Edit(vertexGlsl), Edit(fragmentGlsl));

    static void BeforeBatch(ref IReadOnlyList<(string Glsl, string Stage)> nativeStages, ref IReadOnlyList<(string VertexGlsl, string FragmentGlsl)> legacyPrograms)
    {
        nativeStages = [.. nativeStages.Select(s => (Edit(s.Glsl), s.Stage))];
        legacyPrograms = [.. legacyPrograms.Select(p => (Edit(p.VertexGlsl), Edit(p.FragmentGlsl)))];
    }

    #endregion

    #region Lamps

    /// <summary>
    /// After the client filled this frame's lamp rows.
    /// </summary>
    static void AfterRows(WorldLamps __instance, WorldObjectRenderer? objects)
    {
        if (s_off || __instance.Tiles is not null) return;

        try
        {
            if (!s_checked)
            {
                s_checked = true;
                if (!Choice().IsMatch(AtmosphereShaders.Functions))
                {
                    s_off = true;
                    s_log("walls block lamp light: left out, this MeitouClient's lighting text is not the one the fix knows.");
                    return;
                }
            }
            if (s_tiles?.Of(__instance) != true)
            {
                s_tiles?.Stop();
                s_tiles = new LampTiles(__instance);
            }
            s_tiles.Frame(objects);
        }
        catch (Exception e)
        {
            s_off = true;
            s_tiles?.Stop();
            s_log($"walls block lamp light: turned off for this start, the lamps are the game's: {e}");
            return;
        }
        for (int k = 0; k < __instance._near.Count; k++) __instance._dataValues[k * WorldLamps.DataWidth + 5].Z = 1;
    }

    static void BeforeDispose(WorldLamps __instance)
    {
        if (s_tiles?.Of(__instance) != true) return;

        s_tiles.Dispose();
        s_tiles = null;
    }

    #endregion
}
