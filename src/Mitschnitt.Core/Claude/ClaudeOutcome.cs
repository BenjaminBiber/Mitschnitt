namespace Mitschnitt.Core.Claude;

/// <summary>Ergebnis eines Claude-Aufrufs (contracts/claude-aufruf.md › Schnittstelle).</summary>
public sealed record ClaudeOutcome
{
    /// <summary>Klassifikation.</summary>
    public required ClaudeOutcomeKind Kind { get; init; }

    /// <summary>Strukturiertes Ergebnis als JSON-Text; bei <see cref="ClaudeOutcomeKind.Ok"/> immer gesetzt.</summary>
    public string? StructuredJson { get; init; }

    /// <summary>Feld <c>result</c> der Antwort.</summary>
    public string? RawResult { get; init; }

    /// <summary>Verbrauch.</summary>
    public ClaudeUsage Usage { get; init; } = ClaudeUsage.Empty;

    /// <summary>Fehlerhinweis, bei <see cref="ClaudeOutcomeKind.SchemaError"/> die Schemaverletzungen.</summary>
    public string? Message { get; init; }
}
