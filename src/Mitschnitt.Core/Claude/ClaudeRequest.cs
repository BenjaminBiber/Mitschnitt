namespace Mitschnitt.Core.Claude;

/// <summary>Ein Aufruf des <c>claude</c>-Prozesses (contracts/claude-aufruf.md › Schnittstelle).</summary>
public sealed record ClaudeRequest
{
    /// <summary>Lauf, dem der Verbrauch zugebucht wird; <c>null</c> außerhalb eines Laufs (z. B. Vorprüfung).</summary>
    public long? RunId { get; init; }

    /// <summary>Schritt, z. B. <c>prefilter</c>.</summary>
    public required string Step { get; init; }

    /// <summary>Teil des Schritts, z. B. Themen-ID; leer für den ganzen Schritt.</summary>
    public string ItemKey { get; init; } = "";

    /// <summary>Modell-Alias (<c>haiku</c>, <c>sonnet</c>, <c>opus</c>) oder voller Modellname.</summary>
    public required string Model { get; init; }

    /// <summary>Werkzeug-Freigabe.</summary>
    public ClaudeTools Tools { get; init; } = ClaudeTools.None;

    /// <summary>Zusätzlicher System-Prompt (<c>--append-system-prompt</c>).</summary>
    public string? SystemPrompt { get; init; }

    /// <summary>Prompt, geht über stdin.</summary>
    public required string Prompt { get; init; }

    /// <summary>JSON-Schema des Ergebnisses (<c>--json-schema</c>).</summary>
    public required string JsonSchema { get; init; }

    /// <summary>Arbeitsordner des Prozesses.</summary>
    public required string WorkingDirectory { get; init; }

    /// <summary>Zeitgrenze; danach wird der Prozessbaum beendet.</summary>
    public required TimeSpan Timeout { get; init; }

    /// <summary><c>low</c>, <c>medium</c>, <c>high</c> oder <c>null</c>.</summary>
    public string? Effort { get; init; }

    /// <summary>Gesperrte Domains (Sperrliste); <c>WebFetch</c> darf sie und ihre Unterdomains nicht abrufen.</summary>
    public IReadOnlyList<string> DeniedDomains { get; init; } = [];
}
