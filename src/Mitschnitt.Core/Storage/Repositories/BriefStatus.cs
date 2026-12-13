namespace Mitschnitt.Core.Storage.Repositories;

/// <summary>Zustand des Steckbriefs eines Projekts (<c>projects.brief_status</c>).</summary>
public enum BriefStatus
{
    /// <summary>Noch nicht erstellt.</summary>
    Pending,

    /// <summary>Aktuell.</summary>
    Ready,

    /// <summary>Ordner fehlt oder ist unlesbar.</summary>
    Stale,

    /// <summary>Erstellung fehlgeschlagen.</summary>
    Failed,
}
