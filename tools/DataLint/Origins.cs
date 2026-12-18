using Meitou.Data;
using Meitou.Data.Fcs;

namespace DataLint;

/// <summary>
/// Every data file of the load order read again on its own, so a finding can name the file that causes it: the last one, in load order, that set the
/// value the merged data now holds (the merge keeps no record of which file set which entry or field).
/// </summary>
sealed class Origins
{
    #region Index

    /// <summary>
    /// The files in load order, as the merged data lists them.
    /// </summary>
    public IReadOnlyList<string> Files { get; }

    /// <summary>
    /// Each record id's copies, one per file that holds it, in load order.
    /// </summary>
    readonly Dictionary<string, List<(int File, FcsRecord Record)>> _copies = new(StringComparer.Ordinal);

    /// <summary>
    /// The index of <paramref name="files"/>' records.
    /// </summary>
    Origins(IReadOnlyList<string> files) => Files = files;

    /// <summary>
    /// Reads every file <paramref name="db"/> loaded from <paramref name="order"/>; a file that does not read is passed over (the merge logged it).
    /// </summary>
    public static Origins Read(LoadOrder order, GameDatabase db)
    {
        var origins = new Origins(db.Files);
        for (int i = 0; i < db.Files.Count; i++)
        {
            var entry = order.Entries.FirstOrDefault(e => e.Name == db.Files[i]);
            if (entry is null) continue;

            try
            {
                origins.Add(i, FcsReader.ReadFile(entry.Path));
            }
            catch (Exception e) when (e is IOException or FcsFormatException or InvalidDataException)
            {
                Console.Error.WriteLine($"{entry.Name}: not read again ({e.Message}); its findings name the record's defining file");
            }
        }
        return origins;
    }

    /// <summary>
    /// Adds one file's records.
    /// </summary>
    void Add(int file, FcsFile data)
    {
        foreach (var record in data.Records)
        {
            if (!_copies.TryGetValue(record.StringId, out var list)) _copies[record.StringId] = list = [];
            list.Add((file, record));
        }
    }

    #endregion

    #region Questions

    /// <summary>
    /// Whether <paramref name="file"/> is one of the base game's own files.
    /// </summary>
    public static bool IsBase(string file) => LoadOrder.BaseFiles.Contains(file);

    /// <summary>
    /// The last file whose copy of <paramref name="record"/> passes <paramref name="test"/>; null when none does.
    /// </summary>
    public string? Last(string record, Func<FcsRecord, bool> test)
    {
        if (!_copies.TryGetValue(record, out var list)) return null;

        for (int i = list.Count - 1; i >= 0; i--)
        {
            if (test(list[i].Record)) return Files[list[i].File];
        }
        return null;
    }

    /// <summary>
    /// The last file that adds (or changes the values of) <paramref name="record"/>'s <paramref name="list"/> entry for <paramref name="target"/>.
    /// </summary>
    public string? EntrySetBy(string record, string list, string target) =>
        Last(record, r => r.References.TryGetValue(list, out var entries) && entries.Any(e => e.TargetStringId == target && !e.IsRemoved));

    /// <summary>
    /// The last file that takes <paramref name="record"/>'s <paramref name="list"/> entry for <paramref name="target"/> out, or removes the record.
    /// </summary>
    public string? EntryRemovedBy(string record, string list, string target) =>
        Last(record, r => r.IsRemoved || (r.References.TryGetValue(list, out var entries) && entries.Any(e => e.TargetStringId == target && e.IsRemoved)));

    /// <summary>
    /// The last file that gives <paramref name="record"/> the name <paramref name="name"/>.
    /// </summary>
    public string? NameSetBy(string record, string name) => Last(record, r => r.Name == name);

    /// <summary>
    /// The last file that sets <paramref name="record"/>'s string <paramref name="key"/> to <paramref name="value"/>.
    /// </summary>
    public string? StringSetBy(string record, string key, string value) =>
        Last(record, r => r.Strings.TryGetValue(key, out string? v) && v == value);

    /// <summary>
    /// Every record id any file names as a <c>lines</c> entry of another record, with the records naming it, in load order.
    /// </summary>
    public IEnumerable<(string Parent, string Line)> LineEntries() =>
        _copies.Values.SelectMany(list => list).SelectMany(c => c.Record.References.TryGetValue("lines", out var e)
            ? e.Select(x => (c.Record.StringId, x.TargetStringId))
            : []);

    /// <summary>
    /// The latest of <paramref name="files"/> in load order (null when none is given).
    /// </summary>
    public string? Latest(IEnumerable<string?> files) =>
        files.Where(f => f is not null).OrderBy(f => IndexOf(f!)).LastOrDefault();

    /// <summary>
    /// <paramref name="file"/>'s place in the load order (-1 when not loaded).
    /// </summary>
    int IndexOf(string file)
    {
        for (int i = 0; i < Files.Count; i++)
        {
            if (Files[i] == file) return i;
        }
        return -1;
    }

    #endregion
}
