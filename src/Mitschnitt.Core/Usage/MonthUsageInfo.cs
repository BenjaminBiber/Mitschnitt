using Mitschnitt.Core.Storage.Repositories;

namespace Mitschnitt.Core.Usage;

/// <summary>Monatsverbrauch für die Übersicht: Claude erfasst, ElevenLabs und X in Prozent ihres Limits.</summary>
public sealed record MonthUsageInfo
{
    /// <summary>Monat <c>yyyy-MM</c> (Ortszeit).</summary>
    public required string Month { get; init; }

    /// <summary>Claude-Aufrufe im Monat.</summary>
    public required int ClaudeCalls { get; init; }

    /// <summary>Von <c>claude</c> gemeldete Kosten in USD.</summary>
    public required double ClaudeCostUsd { get; init; }

    /// <summary>ElevenLabs in Prozent des Monatslimits; null ohne Limit.</summary>
    public double? ElevenlabsPercent { get; init; }

    /// <summary>X-API in Prozent des Monatslimits; null ohne Limit.</summary>
    public double? XPercent { get; init; }

    /// <summary>Stellt den laufenden Monat zusammen.</summary>
    public static MonthUsageInfo Create(UsageLedger ledger, LimitPolicy policy)
    {
        ArgumentNullException.ThrowIfNull(ledger);
        ArgumentNullException.ThrowIfNull(policy);
        var claude = ledger.ClaudeMonth();
        return new MonthUsageInfo
        {
            Month = claude.Month,
            ClaudeCalls = claude.Calls,
            ClaudeCostUsd = claude.ReportedCostUsd,
            ElevenlabsPercent = Percent(UsageService.Elevenlabs),
            XPercent = Percent(UsageService.XApi),
        };

        double? Percent(UsageService service)
        {
            var limit = policy.Limit(service);
            return limit > 0 ? Math.Round(ledger.Used(service, claude.Month) * 100 / limit, 1) : null;
        }
    }
}
