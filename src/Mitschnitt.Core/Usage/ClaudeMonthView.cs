namespace Mitschnitt.Core.Usage;

/// <summary>Claude-Verbrauch eines Monats mit Summe und Aufschlüsselung je Lauf (nur erfasst, nie begrenzt).</summary>
public sealed record ClaudeMonthView
{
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

    /// <summary>Verbrauch je Laufart: Podcast, Überblick, außerhalb eines Laufs; nur was vorkam.</summary>
    public required IReadOnlyList<ClaudeKindUsage> ByKind { get; init; }

    /// <summary>Läufe mit Aufrufen im Monat, neueste zuerst; Aufrufe ohne Lauf stehen am Ende.</summary>
    public required IReadOnlyList<ClaudeRunUsage> Runs { get; init; }
}
