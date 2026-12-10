namespace NewsPlug.Core.Pipeline;

/// <summary>Claude-Verbrauch eines Laufs je Schritt, summiert aus <c>claude_calls</c>.</summary>
public sealed record RunStepUsage
{
    /// <summary>Schritt.</summary>
    public required string Step { get; init; }

    /// <summary>Zahl der Aufrufe.</summary>
    public int Calls { get; init; }

    /// <summary>Eingabe-Tokens ohne Cache.</summary>
    public long InputTokens { get; init; }

    /// <summary>Ausgabe-Tokens.</summary>
    public long OutputTokens { get; init; }

    /// <summary>Websuchen.</summary>
    public int WebSearches { get; init; }

    /// <summary>Von Claude gemeldete Kosten in USD, null wenn kein Aufruf sie meldete.</summary>
    public double? ReportedCostUsd { get; init; }

    /// <summary>Gesamtdauer der Aufrufe.</summary>
    public long DurationMs { get; init; }
}
