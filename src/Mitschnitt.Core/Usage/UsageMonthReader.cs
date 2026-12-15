using Mitschnitt.Core.Pipeline;
using Mitschnitt.Core.Storage.Repositories;

namespace Mitschnitt.Core.Usage;

/// <summary>Liest den Monatsverbrauch für <c>usage.month</c>: Claude je Lauf und Schritt, ElevenLabs und X gegen Limit.</summary>
public sealed class UsageMonthReader(UsageLedger ledger, RunRepository runs, LimitPolicy policy)
{
    private static readonly (UsageService Service, string Unit)[] _services =
    [
        (UsageService.Elevenlabs, "CREDITS"),
        (UsageService.XApi, "USD"),
    ];

    /// <summary>Verbrauch eines Monats <c>YYYY-MM</c>; ohne Angabe der aktuelle.</summary>
    public UsageMonthReport Get(string? month = null)
    {
        var current = ledger.CurrentMonth();
        month ??= current;
        return new UsageMonthReport
        {
            Month = month,
            CurrentMonth = current,
            Claude = ClaudeView(ledger.ClaudeCalls(month)),
            Services = [.. _services.Select(s => ServiceView(s.Service, s.Unit, month))],
        };
    }

    private ServiceUsageView ServiceView(UsageService service, string unit, string month)
    {
        var used = ledger.Used(service, month);
        var limit = policy.Limit(service);
        return new ServiceUsageView
        {
            Service = DbValue.FromEnum(service),
            Unit = unit,
            Used = used,
            Limit = limit,
            Percent = limit > 0 ? used / limit * 100 : 0,
            WarnAtPercent = policy.WarnAtPercent,
            WarningReached = used >= policy.WarnThreshold(service),
        };
    }

    private ClaudeMonthView ClaudeView(IReadOnlyList<ClaudeCallRecord> calls)
    {
        var byRun = calls
            .GroupBy(c => c.RunId)
            .Select(g => (RunId: g.Key, Calls: g.ToList(), Run: g.Key is { } id ? runs.Get(id) : null))
            .OrderBy(g => g.RunId is null)
            .ThenByDescending(g => g.Run?.StartedAt)
            .ThenByDescending(g => g.RunId)
            .Select(g => RunView(g.RunId, g.Run, g.Calls))
            .ToList();

        return new ClaudeMonthView
        {
            Calls = calls.Count,
            InputTokens = calls.Sum(c => c.InputTokens),
            OutputTokens = calls.Sum(c => c.OutputTokens),
            WebSearches = calls.Sum(c => c.WebSearches),
            ReportedCostUsd = Cost(calls),
            DurationMs = calls.Sum(c => c.DurationMs),
            ByKind = [.. byRun.GroupBy(r => r.Kind).OrderBy(g => g.Key is null).ThenByDescending(g => g.Key, StringComparer.Ordinal).Select(KindView)],
            Runs = byRun,
        };
    }

    private static ClaudeRunUsage RunView(long? runId, Run? run, List<ClaudeCallRecord> calls) => new()
    {
        RunId = runId,
        Kind = run is null ? null : DbValue.FromEnum(run.Kind),
        Status = run is null ? null : DbValue.FromEnum(run.Status),
        StartedAt = run?.StartedAt,
        Calls = calls.Count,
        InputTokens = calls.Sum(c => c.InputTokens),
        OutputTokens = calls.Sum(c => c.OutputTokens),
        WebSearches = calls.Sum(c => c.WebSearches),
        ReportedCostUsd = Cost(calls),
        DurationMs = calls.Sum(c => c.DurationMs),
        Steps = RunStepUsage.Summarize(calls),
    };

    private static ClaudeKindUsage KindView(IGrouping<string?, ClaudeRunUsage> runs) => new()
    {
        Kind = runs.Key,
        Runs = runs.Count(r => r.RunId is not null && r.Kind is not null),
        Calls = runs.Sum(r => r.Calls),
        InputTokens = runs.Sum(r => r.InputTokens),
        OutputTokens = runs.Sum(r => r.OutputTokens),
        WebSearches = runs.Sum(r => r.WebSearches),
        ReportedCostUsd = runs.Any(r => r.ReportedCostUsd is not null) ? runs.Sum(r => r.ReportedCostUsd ?? 0) : null,
        DurationMs = runs.Sum(r => r.DurationMs),
    };

    private static double? Cost(IReadOnlyCollection<ClaudeCallRecord> calls) =>
        calls.Any(c => c.ReportedCostUsd is not null) ? calls.Sum(c => c.ReportedCostUsd ?? 0) : null;
}
