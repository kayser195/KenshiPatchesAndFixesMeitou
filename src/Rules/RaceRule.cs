namespace KenshiPatchesAndFixesMeitou.Rules;

/// <summary>
/// One race rule: on every dialogue and dialogue line whose race filter (<see cref="Lists"/>) names a pair's <see cref="RacePair.From"/> race but not
/// its <see cref="RacePair.To"/> race, add the <c>To</c> race with the <c>From</c> entry's values, unless the record is excluded
/// (<see cref="Exclusions"/>). Add-if-absent, so running it twice, or after the explicit edits or an original mod made the same change, adds nothing.
/// </summary>
/// <param name="Key">The rule's id: its change set is <c>rules/&lt;Key&gt;</c>, its toggle <c>Rule&lt;Key&gt;</c>.</param>
/// <param name="Heading">The heading (category) it is listed under on the Mods page and in the troubleshooting helper.</param>
/// <param name="Lists">The race filter lists it fills: <c>my race</c> and/or <c>target race</c>.</param>
/// <param name="Pairs">The races it copies, from the one that is there to the one that is added.</param>
/// <param name="Exclusions">The dialogue records it leaves alone.</param>
/// <param name="Description">What it does, for the helper and the log.</param>
public sealed record RaceRule(string Key, string Heading, string[] Lists, RacePair[] Pairs, Exclusion[] Exclusions, string Description)
{
    /// <summary>
    /// The rule's change set id.
    /// </summary>
    public string SetId => "rules/" + Key;
}

/// <summary>
/// A race a rule copies (<paramref name="From"/>, the one the filter already names) and the race it adds (<paramref name="To"/>), with their names
/// in the base game.
/// </summary>
public sealed record RacePair(string From, string FromName, string To, string ToName);

/// <summary>
/// A dialogue record a rule leaves alone: with <see cref="ExclusionScope.Tree"/> the record and every line under it (through <c>lines</c>, at any
/// depth), with <see cref="ExclusionScope.Line"/> the record alone.
/// </summary>
/// <param name="Record">The DIALOGUE or DIALOGUE_LINE string id.</param>
/// <param name="Scope">Whether the lines under it are left alone too.</param>
/// <param name="What">The dialogue's name, or the line's text, in the base game (for people; never matched).</param>
/// <param name="Why">The group it belongs to: recruitment, prison, or another dialogue the source mods left out.</param>
public sealed record Exclusion(string Record, ExclusionScope Scope, string What, string Why);

/// <summary>
/// How far an exclusion reaches.
/// </summary>
public enum ExclusionScope
{
    /// <summary>
    /// The record and every line under it.
    /// </summary>
    Tree,

    /// <summary>
    /// The record alone; the lines under it are not excluded.
    /// </summary>
    Line,
}
