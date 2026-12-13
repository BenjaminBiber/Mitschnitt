namespace Mitschnitt.Core.Storage.Repositories;

/// <summary>Zustand eines Tipps (<c>tips.status</c>).</summary>
public enum TipStatus
{
    /// <summary>Offen, löschbar.</summary>
    Open,

    /// <summary>In eine Folge übernommen.</summary>
    Taken,

    /// <summary>Abgelehnt, Grund in <c>reason</c>.</summary>
    Rejected,
}
