using DataLint;
using Meitou.Content;
using Meitou.Data;

// tools/DataLint: a read-only checker of a load order's game data, for the mod's developer. It reports data bugs of the classes the three source
// mods fix, each with the file that causes it. It never changes the mod's data.
// Usage:
//   dotnet run -c Release -- [--game <Kenshi folder>] [--base | --mods-cfg <mods.cfg>] [--out <folder>] [--name <report name>]
//   dotnet run -c Release -- [--game <Kenshi folder>] --rules [--out <folder>]
//   dotnet run -c Release -- [--game <Kenshi folder>] --integration [--out <folder>]   (reports/integration.md: what this mod carries of each
//   installed mod: the removable, keep and duplicate lists)
// Without --base or --mods-cfg the install's own data/mods.cfg is read. Reports go to <out>/<name>.md and <out>/<name>.json.
var options = Options.Parse(args);
if (options.Game is { } game) Environment.SetEnvironmentVariable("KENSHI_PATH", game);
var install = GameInstall.Locate() ?? throw new InvalidOperationException("Kenshi not found: give --game <folder> or set KENSHI_PATH");

if (options.Rules)
{
    var baseGame = GameDatabase.Load(LoadOrder.BaseGame(install));
    string rulesPath = Path.Combine(options.Out, "race-rules.md");
    File.WriteAllText(rulesPath, RuleReport.Markdown(baseGame, options.DataFolder));
    Console.WriteLine($"wrote {rulesPath}");
    return 0;
}

if (options.Integration)
{
    var baseGame = GameDatabase.Load(LoadOrder.BaseGame(install));
    Directory.CreateDirectory(options.Out);
    string path = Path.Combine(options.Out, "integration.md");
    File.WriteAllText(path, Integration.Markdown(install, baseGame, Path.GetDirectoryName(options.DataFolder)!));
    Console.WriteLine($"wrote {path}");
    return 0;
}

var order = LoadOrders.Of(install, options);
var db = GameDatabase.Load(order);
Console.WriteLine($"{db.Records.Count} records from {db.Files.Count} files ({order.Issues.Count} load order issues)");

var origins = Origins.Read(order, db);
var findings = Checks.Run(db, origins);
Directory.CreateDirectory(options.Out);
var report = new Report(options.Name, options.Title, order, db, findings);
File.WriteAllText(Path.Combine(options.Out, options.Name + ".md"), report.Markdown());
File.WriteAllText(Path.Combine(options.Out, options.Name + ".json"), report.Json());
foreach (var (cls, count) in report.Counts()) Console.WriteLine($"  {cls.Title}: {count}");
Console.WriteLine($"wrote {Path.Combine(options.Out, options.Name)}.md and .json");
return 0;

/// <summary>
/// The command line.
/// </summary>
sealed record Options(string? Game, bool Base, string? ModsCfg, string Out, string Name, bool Rules, string DataFolder, bool Integration)
{
    /// <summary>
    /// The title the report gets.
    /// </summary>
    public string Title => Base ? "Base game" : ModsCfg is null ? "Full load order (the install's mods.cfg)" : $"Load order of {Path.GetFileName(ModsCfg)}";

    /// <summary>
    /// Reads the arguments; the reports default to the mod's <c>reports/</c> folder, the name to <c>base-game</c> or <c>load-order</c>.
    /// </summary>
    public static Options Parse(string[] args)
    {
        string? Arg(string name) => Array.IndexOf(args, name) is int i and >= 0 && i + 1 < args.Length ? args[i + 1] : null;

        string mod = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../.."));
        if (!File.Exists(Path.Combine(mod, "meitou.json"))) mod = Directory.GetCurrentDirectory();
        bool isBase = args.Contains("--base");
        string name = Arg("--name") ?? (isBase ? "base-game" : "load-order");
        return new(Arg("--game"), isBase, Arg("--mods-cfg"), Arg("--out") ?? Path.Combine(mod, "reports"), name, args.Contains("--rules"),
            Path.Combine(mod, "data"), args.Contains("--integration"));
    }
}
