namespace Mitschnitt.Core.Storage.Repositories;

/// <summary>Art einer Buchung im Verbrauchsbuch (<c>usage_ledger.kind</c>).</summary>
public enum UsageEntryKind
{
    /// <summary>Vorgemerkt.</summary>
    Reserved,

    /// <summary>Gebucht.</summary>
    Booked,

    /// <summary>Vormerkung freigegeben.</summary>
    Released,
}
