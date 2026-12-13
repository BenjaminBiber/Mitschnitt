namespace Mitschnitt.Core.Storage.Repositories;

/// <summary>Zeile aus <c>claude_calls</c> – Verbrauch eines Claude-Aufrufs.</summary>
public sealed record ClaudeCallRecord
{
    /// <summary>ID; 0 vor dem Einfügen.</summary>
    public long Id { get; init; }

    /// <summary>Lauf; null außerhalb eines Laufs.</summary>
    public long? RunId { get; init; }

    /// <summary>Schritt.</summary>
    public required string Step { get; init; }

    /// <summary>Teil des Schritts.</summary>
    public string ItemKey { get; init; } = "";

    /// <summary>Modell.</summary>
    public required string Model { get; init; }

    /// <summary>Eingabe-Tokens.</summary>
    public long InputTokens { get; init; }

    /// <summary>Ausgabe-Tokens.</summary>
    public long OutputTokens { get; init; }

    /// <summary>Aus dem Cache gelesene Tokens.</summary>
    public long CacheReadTokens { get; init; }

    /// <summary>In den Cache geschriebene Tokens.</summary>
    public long CacheCreationTokens { get; init; }

    /// <summary>Websuchen.</summary>
    public int WebSearches { get; init; }

    /// <summary>Seitenabrufe.</summary>
    public int WebFetches { get; init; }

    /// <summary>Gemeldete Kosten in USD.</summary>
    public double? ReportedCostUsd { get; init; }

    /// <summary>Dauer in Millisekunden.</summary>
    public long DurationMs { get; init; }

    /// <summary>Zahl der Runden.</summary>
    public int NumTurns { get; init; }

    /// <summary>Ergebnis.</summary>
    public required ClaudeCallOutcome Outcome { get; init; }

    /// <summary>Zeitpunkt.</summary>
    public required DateTimeOffset At { get; init; }
}
