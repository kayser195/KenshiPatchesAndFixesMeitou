using System.Text.Json;
using System.Text.Json.Serialization;

namespace KenshiPatchesAndFixesMeitou.Troubleshoot;

/// <summary>
/// Where the troubleshooting helper is, kept as one line of JSON in the hidden <c>TroubleshootState</c> setting (so in <c>meitou.user.json</c>,
/// written with the toggles it changes). It holds the player's toggles from before the helper started, and the range of units still suspected:
/// headings, then the change sets of the heading found. Units are counted in a fixed order computed from the data and the saved toggles
/// (<see cref="Bisect"/>), so only indices are kept.
/// </summary>
public sealed class TroubleshootState
{
    #region Stages

    /// <summary>
    /// Halving the headings.
    /// </summary>
    public const string Headings = "headings";

    /// <summary>
    /// Turning the one heading left off alone, as no answer has yet shown that turning part of the mod off helps.
    /// </summary>
    public const string VerifyHeading = "verify-heading";

    /// <summary>
    /// Halving the change sets of the heading found.
    /// </summary>
    public const string Sets = "sets";

    /// <summary>
    /// Turning the one change set left off alone, as no answer inside the heading has yet shown that turning sets off helps.
    /// </summary>
    public const string VerifySet = "verify-set";

    /// <summary>
    /// Finished: <see cref="Outcome"/> says what was found.
    /// </summary>
    public const string Finished = "done";

    #endregion

    #region Outcomes

    /// <summary>
    /// One change set causes the problem.
    /// </summary>
    public const string FoundSet = "set";

    /// <summary>
    /// The heading causes it, but no single change set of it does alone.
    /// </summary>
    public const string FoundHeading = "heading";

    /// <summary>
    /// No single heading of the mod causes it.
    /// </summary>
    public const string FoundNothing = "none";

    #endregion

    #region Values

    /// <summary>
    /// The player's toggles and preset when the helper started (invariant text by key, as <c>meitou.user.json</c> keeps them).
    /// </summary>
    [JsonPropertyName("saved")]
    public Dictionary<string, string> Saved { get; set; } = [];

    /// <summary>
    /// The stage.
    /// </summary>
    [JsonPropertyName("stage")]
    public string Stage { get; set; } = Headings;

    /// <summary>
    /// The first suspected unit.
    /// </summary>
    [JsonPropertyName("lo")]
    public int Lo { get; set; }

    /// <summary>
    /// One past the last suspected unit.
    /// </summary>
    [JsonPropertyName("hi")]
    public int Hi { get; set; }

    /// <summary>
    /// While halving: units <see cref="Lo"/> up to here are off at this step.
    /// </summary>
    [JsonPropertyName("mid")]
    public int Mid { get; set; }

    /// <summary>
    /// The toggle key of the heading found (from the sets stage on).
    /// </summary>
    [JsonPropertyName("heading")]
    public string Heading { get; set; } = "";

    /// <summary>
    /// Whether an answer of this stage said "gone": then the units left are known to hold the cause.
    /// </summary>
    [JsonPropertyName("gone")]
    public bool AnyGone { get; set; }

    /// <summary>
    /// The step number, from 1; the data phase notes which step its start ran.
    /// </summary>
    [JsonPropertyName("step")]
    public int Step { get; set; } = 1;

    /// <summary>
    /// The data's fingerprint when the helper started (<see cref="Bisect.Stamp"/>): other data would count the units differently.
    /// </summary>
    [JsonPropertyName("stamp")]
    public string Stamp { get; set; } = "";

    /// <summary>
    /// When finished: <see cref="FoundSet"/>, <see cref="FoundHeading"/> or <see cref="FoundNothing"/>.
    /// </summary>
    [JsonPropertyName("outcome")]
    public string Outcome { get; set; } = "";

    /// <summary>
    /// When finished with <see cref="FoundSet"/>: the change set's id.
    /// </summary>
    [JsonPropertyName("set")]
    public string Set { get; set; } = "";

    /// <summary>
    /// Whether the helper has finished.
    /// </summary>
    [JsonIgnore]
    public bool Done => Stage == Finished;

    #endregion

    #region Text

    /// <summary>
    /// The state as one line of JSON.
    /// </summary>
    public string Encode() => JsonSerializer.Serialize(this);

    /// <summary>
    /// The state in <paramref name="text"/>, or null for an empty or unreadable text.
    /// </summary>
    public static TroubleshootState? Decode(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;

        try
        {
            return JsonSerializer.Deserialize<TroubleshootState>(text);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>
    /// A copy (the helper works on copies, so a refused step changes nothing).
    /// </summary>
    public TroubleshootState Copy() => Decode(Encode())!;

    #endregion
}
