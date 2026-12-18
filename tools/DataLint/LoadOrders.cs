using Meitou.Content;
using Meitou.Data;

namespace DataLint;

/// <summary>
/// The load order a run reads: the base game, the install's own <c>data/mods.cfg</c>, or another <c>mods.cfg</c> resolved against the install's mods.
/// </summary>
static class LoadOrders
{
    /// <summary>
    /// The load order <paramref name="options"/> names.
    /// </summary>
    public static LoadOrder Of(GameInstall install, Options options)
    {
        if (options.Base) return LoadOrder.BaseGame(install);
        if (options.ModsCfg is null) return LoadOrder.FromInstall(install);

        return FromFile(install, options.ModsCfg);
    }

    /// <summary>
    /// The base game followed by the mods <paramref name="modsCfg"/> lists, each found where the game finds mods; one not found is an issue.
    /// </summary>
    static LoadOrder FromFile(GameInstall install, string modsCfg)
    {
        var order = LoadOrder.BaseGame(install);
        var available = LoadOrder.FindMods(install);
        foreach (string name in LoadOrder.ParseModsCfg(File.ReadAllLines(modsCfg)))
        {
            if (order.Entries.Any(e => e.Name == name + ".mod")) continue;

            if (available.TryGetValue(name, out string? path)) order.Entries.Add(new LoadOrderEntry(name + ".mod", path));
            else order.Issues.Add(new GameDataIssue(GameDataIssueKind.MissingFile, name + ".mod", null, "mod file not found (the mods.cfg names it)"));
        }
        return order;
    }
}
