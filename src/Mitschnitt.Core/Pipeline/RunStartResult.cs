using Mitschnitt.Core.Storage.Repositories;

namespace Mitschnitt.Core.Pipeline;

/// <summary>Ergebnis eines Start- oder Fortsetzungsversuchs.</summary>
/// <param name="Status">Ausgang.</param>
/// <param name="RunId">Ausgeführter bzw. bereits aktiver Lauf.</param>
/// <param name="FinalStatus">Endzustand bei <see cref="RunStartStatus.Completed"/>.</param>
public sealed record RunStartResult(RunStartStatus Status, long? RunId, RunStatus? FinalStatus)
{
    /// <summary>Lauf ausgeführt.</summary>
    public static RunStartResult Completed(long runId, RunStatus finalStatus) => new(RunStartStatus.Completed, runId, finalStatus);

    /// <summary>Ein anderer Lauf ist aktiv.</summary>
    public static RunStartResult Busy(long? activeRunId) => new(RunStartStatus.Busy, activeRunId, null);

    /// <summary>Nichts fortzusetzen.</summary>
    public static RunStartResult NothingToResume { get; } = new(RunStartStatus.NothingToResume, null, null);
}
