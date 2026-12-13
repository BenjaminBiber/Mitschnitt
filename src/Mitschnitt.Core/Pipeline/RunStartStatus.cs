namespace Mitschnitt.Core.Pipeline;

/// <summary>Ausgang von <see cref="RunOrchestrator.StartAsync"/> und <see cref="RunOrchestrator.ResumeAsync"/>.</summary>
public enum RunStartStatus
{
    /// <summary>Der Lauf wurde bis zum Ende ausgeführt.</summary>
    Completed,

    /// <summary>Es ist schon ein Lauf aktiv; nichts gestartet.</summary>
    Busy,

    /// <summary>Kein Lauf <c>RUNNING</c> oder <c>PAUSED</c> zum Fortsetzen.</summary>
    NothingToResume,
}
