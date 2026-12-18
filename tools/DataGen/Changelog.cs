using System.Text.RegularExpressions;

namespace DataGen;

/// <summary>
/// One entry of the Unofficial Patches' <c>Changelog.txt</c>: an included mod (its <c>Title:</c>, with the author <c>Credits.txt</c> thanks for
/// it) or one of the author's own changes (the first sentence of its <c>- </c> paragraph), with the record names its lines quote.
/// </summary>
sealed record ChangelogEntry(int Order, string Label, HashSet<string> Records);

/// <summary>
/// Reads the Unofficial Patches' changelog and credits into <see cref="ChangelogEntry"/>s, to label change sets with the entry that names their
/// records. Labels only: nothing here sets a value.
/// </summary>
static partial class Changelog
{
    /// <summary>
    /// The entries, newest first (the file's order); entries under "Removed" or "Reverted" headers are left out, as their changes are gone.
    /// </summary>
    public static List<ChangelogEntry> Read(string changelogPath, string creditsPath)
    {
        var authors = Credits(creditsPath);
        var entries = new List<ChangelogEntry>();
        string? label = null;
        string? title = null;
        var records = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        bool removed = false;
        string header = "";

        void Close()
        {
            if (label is not null && !removed && records.Count > 0) entries.Add(new(entries.Count, label, [.. records]));
            label = null;
            records = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        }

        foreach (string raw in File.ReadLines(changelogPath))
        {
            string line = raw.TrimEnd();
            if (line.StartsWith("Title:", StringComparison.Ordinal))
            {
                Close();
                string name = line["Title:".Length..].Trim();
                removed = header.StartsWith("Removed", StringComparison.Ordinal) || header.StartsWith("Reverted", StringComparison.Ordinal);
                title = authors.TryGetValue(name, out string? author) ? $"{name} (by {author})" : name;
                label = title;
            }
            else if (line.StartsWith("- ", StringComparison.Ordinal))
            {
                Close();
                if (title is null) removed = false;
                label = title is null ? FirstSentence(line[2..]) : $"{title}: {FirstSentence(line[2..])}";
            }
            else if (Header().IsMatch(line))
            {
                Close();
                header = line;
                title = null;
                removed = false;
            }
            else if (line.StartsWith('='))
            {
                Close();
                title = null;
            }
            else if (label is not null && line.TrimStart().StartsWith('*'))
            {
                foreach (Match m in Quoted().Matches(line)) records.Add(Norm(m.Groups[1].Value));
                foreach (Match m in QuotedWithApostrophe().Matches(line)) records.Add(Norm(m.Groups[1].Value));
            }
        }
        Close();
        return entries;
    }

    /// <summary>
    /// <c>Credits.txt</c>'s "Author for Mod A, Mod B, and Mod C" lines as title to author.
    /// </summary>
    static Dictionary<string, string> Credits(string path)
    {
        var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (!File.Exists(path)) return result;

        foreach (string line in File.ReadLines(path))
        {
            int at = line.IndexOf(" for ", StringComparison.Ordinal);
            if (at <= 0) continue;

            string author = line[..at].Trim();
            foreach (string part in Regex.Split(line[(at + 5)..], ", and |, | and "))
            {
                string title = part.Trim().Trim('"');
                if (title.Length > 0) result.TryAdd(title, author);
            }
        }
        return result;
    }

    /// <summary>
    /// A record name as the changelog and the records are compared: trimmed, runs of spaces as one.
    /// </summary>
    public static string Norm(string name) => Regex.Replace(name.Trim(), @"\s+", " ");

    /// <summary>
    /// The paragraph's first sentence, at most 160 characters.
    /// </summary>
    static string FirstSentence(string text)
    {
        int end = text.IndexOf(". ", StringComparison.Ordinal);
        string s = (end > 0 ? text[..(end + 1)] : text).Trim();
        return s.Length <= 160 ? s : s[..157] + "...";
    }

    /// <summary>
    /// A name in single quotes.
    /// </summary>
    [GeneratedRegex("'([^']+)'")]
    private static partial Regex Quoted();

    /// <summary>
    /// A name in single quotes that holds an apostrophe ('Trader's Edge'), ended by a quote before punctuation or a following word.
    /// </summary>
    [GeneratedRegex(@"'([^']*'[^']*?)'(?=[,.:;)]|\s*$|\s+(?:any|in|based|to|and|with|from|has|had|have|is|was|were|so|as|now|for|by|armour|item|building|squad|character|faction|town|dialogue|race)\b)")]
    private static partial Regex QuotedWithApostrophe();

    /// <summary>
    /// A section header: "Added the following mod:", "Removed parts of the following mod:", "Additional changes made by me:" and the like.
    /// </summary>
    [GeneratedRegex(@"^(Added|Removed|Reverted|Re-added|Additional|Readded)\b.*:$")]
    private static partial Regex Header();
}
