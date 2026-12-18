using KenshiPatchesAndFixesMeitou.Model;
using Meitou.Content;
using Meitou.Data;
using Meitou.Data.Fcs;

namespace DataGen;

/// <summary>
/// The standalone mods that make some of the data's changes themselves under their own ids, so that with both in the load order the same content
/// would apply twice. A change set whose every edit such a mod makes (<see cref="Coverage.Made"/>), one of them under another id or an added
/// record, gets the mod in <see cref="ChangeSet.ProvidedBy"/>: while the mod is in the load order the set is left out and the mod's copy is
/// kept. A set of which the mod makes only some reference edits is split first: those edits become a set of their own, right after it, the rest
/// staying as it was. Coverage is checked against the installed mod at generation time, so the marks follow that mod's current version.
/// </summary>
static class Standalone
{
    /// <summary>
    /// The mods (their file names without <c>.mod</c>) and what they share with the data.
    /// </summary>
    public static readonly (string Mod, string What)[] Mods =
    [
        ("GuardsGiveAShit", "its rescue addon (AI package 'addon- rescue squad'), which the Unofficial Patches took in under its own ids"),
        ("Splints", "its 'Splint' AI task, which the Unofficial Patches took in under its own id for guard and town AI packages"),
    ];

    /// <summary>
    /// Marks and splits the sets of <paramref name="files"/> for each mod of <see cref="Mods"/> found in <paramref name="install"/>; a mod not
    /// installed keeps the marks and splits of the earlier data (<paramref name="previous"/>, <see cref="Previous.Replay"/>), or is reported and
    /// left unmarked without it.
    /// </summary>
    public static void Mark(List<DataFile> files, Coverage data, GameInstall install, GameDatabase db, List<string> notes,
        Dictionary<string, DataFile>? previous = null)
    {
        var found = LoadOrder.FindMods(install);
        foreach (var (mod, _) in Mods)
        {
            if (!found.TryGetValue(mod, out string? path))
            {
                notes.Add(previous is null
                    ? $"standalone mod {mod} is not installed: no set is marked as provided by it"
                    : Previous.Replay(files, previous, mod));
                continue;
            }

            var coverage = data.Of(mod + ".mod", Statements.Read(mod, FcsReader.ReadFile(path), db));
            var made = Coverage.Made(coverage, out var copied);
            int whole = 0, split = 0;
            foreach (var file in files)
            {
                for (int i = 0; i < file.ChangeSets.Count; i++)
                {
                    var set = file.ChangeSets[i];
                    var provided = set.Edits.Where(e => made.Contains(EditKeys.Of(e))).ToList();
                    if (provided.Count == 0 || !provided.Any(e => copied.Contains(EditKeys.Of(e)))) continue;

                    if (provided.Count == set.Edits.Count)
                    {
                        (set.ProvidedBy ??= []).Add(mod + ".mod");
                        whole++;
                        continue;
                    }

                    if (provided.Any(e => e.Op != EditOps.Reference))
                    {
                        notes.Add($"{set.Id}: {mod} makes {provided.Count} of its {set.Edits.Count} edits, not only references: not split, not marked");
                        continue;
                    }

                    set.Edits = [.. set.Edits.Except(provided)];
                    file.ChangeSets.Insert(i + 1, new ChangeSet
                    {
                        Id = $"{set.Id}/{ChangeSets.Slug(mod)}",
                        Source = set.Source,
                        Kind = set.Kind,
                        Category = set.Category,
                        Description = $"{set.Description} (The part {mod}.mod makes itself, on its own so it can be left out while that mod is in "
                            + "your load order.)",
                        Edits = provided,
                        Requires = set.Requires,
                        ProvidedBy = [mod + ".mod"],
                    });
                    i++;
                    split++;
                }
            }
            notes.Add($"standalone mod {mod}: {whole} sets marked as provided by it, {split} split so their part it makes is");
        }
    }
}
