namespace Mitschnitt.Core.Claude;

/// <summary>Verbrauch eines Claude-Aufrufs, wie ihn <c>claude</c> meldet (research.md › R2).</summary>
public sealed record ClaudeUsage
{
    /// <summary>Kein Verbrauch, z. B. wenn die Ausgabe nicht lesbar war.</summary>
    public static ClaudeUsage Empty { get; } = new();

    /// <summary>Eingabe-Tokens.</summary>
    public long InputTokens { get; init; }

    /// <summary>Ausgabe-Tokens.</summary>
    public long OutputTokens { get; init; }

    /// <summary>Aus dem Cache gelesene Tokens.</summary>
    public long CacheRead { get; init; }

    /// <summary>In den Cache geschriebene Tokens.</summary>
    public long CacheCreation { get; init; }

    /// <summary>Websuchen (Summe über <c>modelUsage</c>).</summary>
    public int WebSearches { get; init; }

    /// <summary>Seitenabrufe.</summary>
    public int WebFetches { get; init; }

    /// <summary>Gemeldete Kosten in USD (nur Anzeige).</summary>
    public double? ReportedCostUsd { get; init; }

    /// <summary>Dauer in Millisekunden.</summary>
    public long DurationMs { get; init; }

    /// <summary>Zahl der Runden.</summary>
    public int NumTurns { get; init; }
}
