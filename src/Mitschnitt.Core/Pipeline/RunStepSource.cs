namespace Mitschnitt.Core.Pipeline;

/// <summary>Quelle hinter einem Element <c>source:&lt;id&gt;</c> der Sammelschritte, für <c>runs.get</c>.</summary>
public sealed record RunStepSource
{
    /// <summary>Kennung der Quelle.</summary>
    public required long Id { get; init; }

    /// <summary>Typ wie <c>sources.type</c>, z. B. <c>HN_STORIES</c>.</summary>
    public required string Type { get; init; }

    /// <summary>Wert der Quelle (Feed-Adresse, Subreddit, Suchanfrage …).</summary>
    public required string Value { get; init; }

    /// <summary>Anzeigename, falls vergeben.</summary>
    public string? Label { get; init; }
}
