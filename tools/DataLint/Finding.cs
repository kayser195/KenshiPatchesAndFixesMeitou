namespace DataLint;

/// <summary>
/// One class of data bug: its key, title, confidence and what it means in play.
/// </summary>
sealed record FindingClass(string Key, string Title, string Confidence, string Meaning)
{
    /// <summary>
    /// A list entry names a record that no loaded file defines.
    /// </summary>
    public static readonly FindingClass MissingReference = new("missing-reference", "Reference to a missing record", "high",
        "A list entry names a record that no loaded file defines. The game skips the entry, so whatever it should add (a squad member, an item, a "
        + "condition) is silently missing. Usually a mod needs another mod that is not loaded, or names a record an update removed.");

    /// <summary>
    /// A file changes a record that no earlier file defines.
    /// </summary>
    public static readonly FindingClass ChangeOfUndefined = new("change-of-undefined", "A mod changes a record nothing defines", "high",
        "A file changes a record that no file before it defines. The game makes the record from the change alone, which usually holds only the "
        + "changed fields, so the record is incomplete. The mod probably needs another mod loaded before it.");

    /// <summary>
    /// A dialogue line that no dialogue or line lists.
    /// </summary>
    public static readonly FindingClass OrphanLine = new("orphan-line", "Orphaned dialogue line", "high",
        "No dialogue and no other line lists this line, so it can never be said. Either leftover content or a link a mod lost.");

    /// <summary>
    /// Two conditions on one line that no value can pass together.
    /// </summary>
    public static readonly FindingClass ContradictoryConditions = new("contradictory-conditions", "Contradictory conditions", "high",
        "Two conditions of one line test the same thing (condition, who, tag) with comparisons no value passes together. All conditions must pass, so "
        + "the line can never be said.");

    /// <summary>
    /// Sibling lines that are the same.
    /// </summary>
    public static readonly FindingClass DuplicateSiblings = new("duplicate-siblings", "Duplicate sibling lines", "high",
        "One dialogue or line lists two or more lines with the same text, conditions, filters and settings. Each copy is chosen like a separate "
        + "line, so that line comes up more often than intended; usually a copy-paste leftover.");

    /// <summary>
    /// Records of one type with the same name and content.
    /// </summary>
    public static readonly FindingClass IdenticalRecords = new("identical-records", "Identical record copies", "high",
        "Two or more records of one type have the same name and the same content. Usually one mod copied another's record under a new id; a later "
        + "fix to one copy does not reach the others.");

    /// <summary>
    /// A name with spaces at either end.
    /// </summary>
    public static readonly FindingClass NameSpaces = new("name-spaces", "Name with leading or trailing spaces", "high",
        "The record's name starts or ends with a space. Harmless in play, but such names sort and match wrongly (a search for the exact name misses "
        + "it, two records look alike in lists).");

    /// <summary>
    /// A rare word one letter from a common one.
    /// </summary>
    public static readonly FindingClass Typo = new("typo", "Typo candidate", "low",
        "A word that appears only once in all the text is one letter away from a word that appears often. Many are typos, but dialect, names and "
        + "real words (weather/leather) are flagged too: check each by eye.");

    /// <summary>
    /// Every class, in report order.
    /// </summary>
    public static readonly IReadOnlyList<FindingClass> All =
        [MissingReference, ChangeOfUndefined, OrphanLine, ContradictoryConditions, DuplicateSiblings, IdenticalRecords, NameSpaces, Typo];
}

/// <summary>
/// One finding: its class, the file that causes it, the record (id, name, type) and a plain description.
/// </summary>
sealed record Finding(FindingClass Class, string CausedBy, string Record, string RecordName, string RecordType, string Description);
