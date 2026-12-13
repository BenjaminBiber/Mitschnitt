using Mitschnitt.Core.Storage.Repositories;

namespace Mitschnitt.Core.Usage;

/// <summary>Offene Vormerkung im Verbrauchsbuch; wird gebucht oder freigegeben.</summary>
public sealed record UsageReservation(long Id, UsageService Service, string Month, double Amount, long? RunId);
