using System.Globalization;
using Mitschnitt.Core.Storage.Repositories;

namespace Mitschnitt.Core.Usage;

/// <summary>
/// Verbrauchsbuch der kostenpflichtigen Dienste: vor einem Aufruf vormerken, danach buchen oder freigeben.
/// Das Limit wird beim Vormerken durchgesetzt; Claude wird nur zusammengefasst, nie begrenzt.
/// </summary>
public sealed class UsageLedger(UsageLedgerRepository ledger, ClaudeCallRepository claudeCalls, LimitPolicy policy, TimeProvider time)
{
    /// <summary>
    /// Wird bei der Buchung ausgelöst, mit der die Warnschwelle im Monat erstmals erreicht wird (höchstens einmal je Monat und Dienst).
    /// Der Aufruf kommt auf dem Thread des Buchenden.
    /// </summary>
    public event EventHandler<UsageStatus>? WarningDue;

    /// <summary>Monat <c>YYYY-MM</c> in Ortszeit für den aktuellen Zeitpunkt.</summary>
    public string CurrentMonth() => time.GetLocalNow().ToString("yyyy-MM", CultureInfo.InvariantCulture);

    /// <summary>Monatsverbrauch eines Dienstes (Standard: aktueller Monat).</summary>
    public double Used(UsageService service, string? month = null) => ledger.MonthlyUsage(service, month ?? CurrentMonth());

    /// <summary>Restkontingent eines Dienstes im aktuellen Monat.</summary>
    public double Remaining(UsageService service) => policy.Remaining(service, Used(service));

    /// <summary>Prüft vor einem kostenpflichtigen Aufruf, ob <paramref name="amount"/> noch ins Monatslimit passt.</summary>
    public bool CanSpend(UsageService service, double amount) => policy.Allows(service, Used(service), amount);

    /// <summary>
    /// Merkt <paramref name="amount"/> vor. Gibt null zurück, wenn das Monatslimit dadurch überschritten würde;
    /// dann wird nichts eingetragen.
    /// </summary>
    public UsageReservation? Reserve(UsageService service, double amount, long? runId = null, string? detail = null)
    {
        var month = CurrentMonth();
        if (!policy.Allows(service, ledger.MonthlyUsage(service, month), amount))
            return null;

        var id = ledger.Add(Entry(service, month, amount, UsageEntryKind.Reserved, runId, detail));
        return new UsageReservation(id, service, month, amount, runId);
    }

    /// <summary>
    /// Schließt die Vormerkung und bucht den tatsächlichen Verbrauch im Monat der Vormerkung.
    /// Der Stand meldet, ob damit die Warnschwelle erstmals im Monat erreicht wurde.
    /// </summary>
    public UsageStatus Book(UsageReservation reservation, double actualAmount, string? detail = null)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(actualAmount);
        ledger.Add(Entry(reservation.Service, reservation.Month, reservation.Amount, UsageEntryKind.Released, reservation.RunId, detail));
        ledger.Add(Entry(reservation.Service, reservation.Month, actualAmount, UsageEntryKind.Booked, reservation.RunId, detail));
        var status = Status(reservation.Service, reservation.Month);
        if (status.WarningDue)
        {
            WarningDue?.Invoke(this, status);
        }

        return status;
    }

    /// <summary>Gibt eine Vormerkung ohne Verbrauch frei, z. B. wenn der Aufruf scheiterte.</summary>
    public UsageStatus Release(UsageReservation reservation, string? detail = null)
    {
        ledger.Add(Entry(reservation.Service, reservation.Month, reservation.Amount, UsageEntryKind.Released, reservation.RunId, detail));
        return Status(reservation.Service, reservation.Month);
    }

    /// <summary>Claude-Verbrauch eines Monats (Ortszeit) aus <c>claude_calls</c>, ohne Grenze.</summary>
    public ClaudeMonthSummary ClaudeMonth(string? month = null)
    {
        month ??= CurrentMonth();
        var calls = ClaudeCalls(month);
        return new ClaudeMonthSummary(
            month,
            calls.Count,
            calls.Sum(c => c.InputTokens),
            calls.Sum(c => c.OutputTokens),
            calls.Sum(c => c.CacheReadTokens),
            calls.Sum(c => c.CacheCreationTokens),
            calls.Sum(c => c.ReportedCostUsd ?? 0),
            calls.Sum(c => c.DurationMs));
    }

    /// <summary>Einzelne Claude-Aufrufe eines Monats (Ortszeit, Standard: aktueller Monat) in zeitlicher Reihenfolge.</summary>
    public IReadOnlyList<ClaudeCallRecord> ClaudeCalls(string? month = null)
    {
        var first = DateTime.ParseExact(month ?? CurrentMonth(), "yyyy-MM", CultureInfo.InvariantCulture);
        return claudeCalls.ListBetween(LocalStart(first), LocalStart(first.AddMonths(1)));
    }

    private DateTimeOffset LocalStart(DateTime localDate)
    {
        var offset = time.LocalTimeZone.GetUtcOffset(localDate);
        return new DateTimeOffset(DateTime.SpecifyKind(localDate, DateTimeKind.Unspecified), offset);
    }

    private UsageStatus Status(UsageService service, string month)
    {
        // Die Warnung ist fällig, wenn die zuletzt eingetragene Zeile die Schwelle im Monat als erste erreicht hat.
        // So entsteht sie höchstens einmal je Monat und Dienst, ohne eigenen Zustand außerhalb des Buchs.
        var threshold = policy.WarnThreshold(service);
        var entries = ledger.List(service, month);
        double sum = 0;
        var firstReached = -1;
        for (var i = 0; i < entries.Count; i++)
        {
            sum += entries[i].Kind == UsageEntryKind.Released ? -entries[i].Amount : entries[i].Amount;
            if (firstReached < 0 && sum >= threshold && entries[i].Kind == UsageEntryKind.Booked)
                firstReached = i;
        }

        return new UsageStatus(service, month, sum, policy.Limit(service), firstReached >= 0 && firstReached == entries.Count - 1);
    }

    private UsageEntry Entry(UsageService service, string month, double amount, UsageEntryKind kind, long? runId, string? detail) => new()
    {
        Service = service, Month = month, Amount = amount, Kind = kind, RunId = runId, Detail = detail, At = time.GetUtcNow(),
    };
}
