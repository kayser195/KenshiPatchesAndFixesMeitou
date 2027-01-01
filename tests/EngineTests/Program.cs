using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.Loader;

namespace EngineTests;

/// <summary>
/// Runs the engine tests: a console runner (no test framework, nothing to download), exit code = failed checks. Needs KENSHI_PATH (or another way
/// <c>GameInstall.Locate</c> finds Kenshi) and the installed release named by MeitouGameDir.
/// </summary>
static class Program
{
    /// <summary>
    /// The installed release folder the game's assemblies are loaded from.
    /// </summary>
    static readonly string GameDir = typeof(Program).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>()
        .First(a => a.Key == "MeitouGameDir").Value!;

    /// <summary>
    /// Points assembly loading at the installed release, then runs the tests (in a method of its own, so no game type is touched before).
    /// </summary>
    static int Main(string[] args)
    {
        AssemblyLoadContext.Default.Resolving += Resolve;
        return RunAll(args);
    }

    /// <summary>
    /// The installed release's copy of an assembly the output folder lacks.
    /// </summary>
    static Assembly? Resolve(AssemblyLoadContext context, AssemblyName name)
    {
        string path = Path.Combine(GameDir, name.Name + ".dll");
        return File.Exists(path) ? context.LoadFromAssemblyPath(path) : null;
    }

    /// <summary>
    /// Every scenario, or those whose name contains the first argument.
    /// </summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    static int RunAll(string[] args)
    {
        var checks = new Checks();
        // TEST_SHARD="2/5" runs the scenarios 2, 7, 12 ... so five processes can share the list.
        int[] shard = [.. (Environment.GetEnvironmentVariable("TEST_SHARD") ?? "").Split('/', StringSplitOptions.RemoveEmptyEntries).Select(int.Parse)];
        int index = 0;
        foreach (var (name, scenario) in Scenarios.All.Concat(MeitouScenarios.All).Concat(StorageScenarios.All).Concat(DummyScenarios.All).Concat(RuleScenarios.All).Concat(PageScenarios.All).Concat(WorkshopScenarios.All).Concat(SmallModScenarios.All).Concat(MineStorageScenarios.All).Concat(CodeFixScenarios.All))
        {
            if (args.Length > 0 && !name.Contains(args[0], StringComparison.OrdinalIgnoreCase)) continue;
            if (shard.Length == 2 && index++ % shard[1] != shard[0]) continue;

            Console.WriteLine($"== {name}");
            try
            {
                scenario(checks);
            }
            catch (MissingModException e)
            {
                checks.Skip($"{name}: {e.Message}");
            }
            catch (Exception e)
            {
                checks.That(false, $"{name} threw", e.ToString());
            }
        }

        Console.WriteLine($"\n{checks.Passed} passed, {checks.Failed} failed{(checks.Skipped > 0 ? $", {checks.Skipped} scenarios skipped" : "")}");
        return checks.Failed;
    }
}

/// <summary>
/// Counts and prints checks.
/// </summary>
sealed class Checks
{
    /// <summary>
    /// Checks that held.
    /// </summary>
    public int Passed { get; private set; }

    /// <summary>
    /// Checks that failed.
    /// </summary>
    public int Failed { get; private set; }

    /// <summary>
    /// Scenarios that could not run (a mod they need is not installed); neither passed nor failed.
    /// </summary>
    public int Skipped { get; private set; }

    /// <summary>
    /// A scenario that could not run, and why.
    /// </summary>
    public void Skip(string why)
    {
        Skipped++;
        Console.WriteLine($"  SKIP {why}");
    }

    /// <summary>
    /// One check, with its detail printed when it fails.
    /// </summary>
    public void That(bool ok, string what, string detail = "")
    {
        if (ok) Passed++;
        else Failed++;

        Console.WriteLine($"  {(ok ? "PASS" : "FAIL")} {what}{(ok || detail.Length == 0 ? "" : "\n       " + detail)}");
    }

    /// <summary>
    /// A check that <paramref name="problems"/> is empty, printing the first few.
    /// </summary>
    public void None(IReadOnlyCollection<string> problems, string what) =>
        That(problems.Count == 0, $"{what} ({problems.Count} problems)", string.Join("\n       ", problems.Take(8)));
}

/// <summary>
/// A scenario needs a mod that is not installed (in the Workshop folder or the game's mods folder).
/// </summary>
sealed class MissingModException(string mod) : Exception($"{mod} is not installed, so this scenario cannot run")
{
    /// <summary>
    /// The mod's name.
    /// </summary>
    public string Mod { get; } = mod;
}
