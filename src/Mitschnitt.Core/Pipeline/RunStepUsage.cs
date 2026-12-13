using Mitschnitt.Core.Storage.Repositories;

namespace Mitschnitt.Core.Pipeline;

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

    /// <summary>Fasst Aufrufe je Schritt zusammen, in der Reihenfolge der Pipeline (Unbekanntes zuletzt).</summary>
    public static IReadOnlyList<RunStepUsage> Summarize(IEnumerable<ClaudeCallRecord> calls)
    {
        ArgumentNullException.ThrowIfNull(calls);
        var order = PipelineSteps.Order.ToList();
        return [.. calls
            .GroupBy(c => c.Step, StringComparer.Ordinal)
            .OrderBy(g => order.IndexOf(g.Key) is var index and >= 0 ? index : int.MaxValue)
            .Select(g => new RunStepUsage
            {
                Step = g.Key,
                Calls = g.Count(),
                InputTokens = g.Sum(c => c.InputTokens),
                OutputTokens = g.Sum(c => c.OutputTokens),
                WebSearches = g.Sum(c => c.WebSearches),
                ReportedCostUsd = g.Any(c => c.ReportedCostUsd is not null) ? g.Sum(c => c.ReportedCostUsd ?? 0) : null,
                DurationMs = g.Sum(c => c.DurationMs),
            })];
    }
}
