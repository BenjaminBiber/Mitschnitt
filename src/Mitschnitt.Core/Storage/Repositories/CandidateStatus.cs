namespace Mitschnitt.Core.Storage.Repositories;

/// <summary>Zustand eines Kandidaten (<c>candidates.status</c>): NEW → SCORED / REJECTED → SELECTED / DROPPED → COVERED.</summary>
public enum CandidateStatus
{
    /// <summary>Neu.</summary>
    New,

    /// <summary>Vorsortiert.</summary>
    Scored,

    /// <summary>Abgelehnt.</summary>
    Rejected,

    /// <summary>Für die Folge ausgewählt.</summary>
    Selected,

    /// <summary>Nach Auswahl verworfen.</summary>
    Dropped,

    /// <summary>In einer Folge behandelt.</summary>
    Covered,
}
