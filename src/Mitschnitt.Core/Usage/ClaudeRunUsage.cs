using Mitschnitt.Core.Pipeline;

namespace Mitschnitt.Core.Usage;

/// <summary>Claude-Verbrauch eines Laufs in einem Monat, je Schritt aufgeschlüsselt.</summary>
public sealed record ClaudeRunUsage
{
    /// <summary>Lauf; null für Aufrufe außerhalb eines Laufs.</summary>
    public long? RunId { get; init; }

    /// <summary><c>PODCAST</c> oder <c>OVERVIEW</c>; null außerhalb eines Laufs.</summary>
    public string? Kind { get; init; }

    /// <summary>Zustand des Laufs wie <c>runs.status</c>; null außerhalb eines Laufs.</summary>
    public string? Status { get; init; }

    /// <summary>Beginn des Laufs; null außerhalb eines Laufs.</summary>
    public DateTimeOffset? StartedAt { get; init; }

    /// <summary>Zahl der Aufrufe.</summary>
    public int Calls { get; init; }

    /// <summary>Eingabe-Tokens ohne Cache.</summary>
    public long InputTokens { get; init; }

    /// <summary>Ausgabe-Tokens.</summary>
    public long OutputTokens { get; init; }

    /// <summary>Websuchen.</summary>
    public int WebSearches { get; init; }

    /// <summary>Gemeldete Kosten in USD, null wenn kein Aufruf sie meldete.</summary>
    public double? ReportedCostUsd { get; init; }

    /// <summary>Gesamtdauer der Aufrufe.</summary>
    public long DurationMs { get; init; }

    /// <summary>Verbrauch je Schritt in Pipeline-Reihenfolge.</summary>
    public required IReadOnlyList<RunStepUsage> Steps { get; init; }
}
