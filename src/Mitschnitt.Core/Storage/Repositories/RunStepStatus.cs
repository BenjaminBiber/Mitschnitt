namespace Mitschnitt.Core.Storage.Repositories;

/// <summary>Zustand eines Checkpoints (<c>run_steps.status</c>).</summary>
public enum RunStepStatus
{
    /// <summary>Wartet.</summary>
    Pending,

    /// <summary>Läuft.</summary>
    Running,

    /// <summary>Angehalten.</summary>
    Paused,

    /// <summary>Erledigt.</summary>
    Done,

    /// <summary>Übersprungen.</summary>
    Skipped,

    /// <summary>Fehlgeschlagen.</summary>
    Failed,
}
