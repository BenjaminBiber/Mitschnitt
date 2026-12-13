using Mitschnitt.Core.Storage.Repositories;

namespace Mitschnitt.Core.Usage;

/// <summary>Stand eines Dienstes in einem Monat nach einer Buchung.</summary>
/// <param name="Service">Dienst.</param>
/// <param name="Month">Monat <c>YYYY-MM</c>.</param>
/// <param name="Used">Monatsverbrauch inklusive offener Vormerkungen.</param>
/// <param name="Limit">Monatslimit.</param>
/// <param name="WarningDue">Wahr genau bei der Buchung, mit der die Warnschwelle im Monat erstmals erreicht wurde.</param>
public sealed record UsageStatus(UsageService Service, string Month, double Used, double Limit, bool WarningDue);
