using Mitschnitt.Core.Storage.Repositories;

namespace Mitschnitt.Core.Usage;

/// <summary>Nutzdaten des Ereignisses <c>usage.warning</c> <c>{service, percent}</c> (contracts/webview-bridge.md).</summary>
/// <param name="Service">Dienst wie <c>usage_ledger.service</c>.</param>
/// <param name="Percent">Verbrauchter Anteil des Monatslimits, abgerundet auf ganze Prozent.</param>
public sealed record UsageWarningPayload(string Service, int Percent)
{
    /// <summary>Überträgt den Stand nach der Buchung, die die Schwelle erreicht hat.</summary>
    public static UsageWarningPayload From(UsageStatus status)
    {
        ArgumentNullException.ThrowIfNull(status);
        var percent = status.Limit > 0 ? (int)Math.Floor(status.Used / status.Limit * 100) : 0;
        return new UsageWarningPayload(DbValue.FromEnum(status.Service), percent);
    }
}
