namespace Mitschnitt.Core.Usage;

/// <summary>Claude-Verbrauch einer Laufart in einem Monat.</summary>
public sealed record ClaudeKindUsage
{
    /// <summary><c>PODCAST</c> oder <c>OVERVIEW</c>; null für Aufrufe außerhalb eines Laufs.</summary>
    public string? Kind { get; init; }

    /// <summary>Läufe mit Aufrufen im Monat; 0 außerhalb eines Laufs.</summary>
    public int Runs { get; init; }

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
}
