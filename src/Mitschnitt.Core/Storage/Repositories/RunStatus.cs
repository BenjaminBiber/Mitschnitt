namespace Mitschnitt.Core.Storage.Repositories;

/// <summary>Zustand eines Laufs (<c>runs.status</c>); höchstens ein Lauf ist <see cref="Running"/> oder <see cref="Paused"/>.</summary>
public enum RunStatus
{
    /// <summary>Läuft.</summary>
    Running,

    /// <summary>Angehalten (Abo-Limit, Netz).</summary>
    Paused,

    /// <summary>Erfolgreich.</summary>
    Succeeded,

    /// <summary>Teilweise erfolgreich.</summary>
    Partial,

    /// <summary>Nichts Neues.</summary>
    Nothing,

    /// <summary>Fehlgeschlagen.</summary>
    Failed,

    /// <summary>Claude nicht nutzbar.</summary>
    Blocked,
}
