namespace Mitschnitt.Core.Usage;

/// <summary>Claude-Verbrauch eines Monats; nur erfasst, nie begrenzt.</summary>
public sealed record ClaudeMonthSummary(
    string Month,
    int Calls,
    long InputTokens,
    long OutputTokens,
    long CacheReadTokens,
    long CacheCreationTokens,
    double ReportedCostUsd,
    long DurationMs);
