using Mitschnitt.Core.Storage.Repositories;

namespace Mitschnitt.Core.Pipeline;

/// <summary>Nutzdaten des Ereignisses <c>run.finished</c> <c>{runId, status, episodeId?}</c> (contracts/webview-bridge.md).</summary>
/// <param name="RunId">Lauf.</param>
/// <param name="Status">Endzustand wie <c>runs.status</c>.</param>
/// <param name="EpisodeId">Entstandene Folge oder null.</param>
/// <param name="Message">Ursache bei Abbruch oder null.</param>
public sealed record RunFinishedPayload(long RunId, string Status, long? EpisodeId, string? Message)
{
    /// <summary>Überträgt den Endstand eines Laufs.</summary>
    public static RunFinishedPayload From(RunProgress progress, long? episodeId)
    {
        ArgumentNullException.ThrowIfNull(progress);
        return new RunFinishedPayload(progress.RunId, DbValue.FromEnum(progress.RunStatus), episodeId, progress.Message);
    }
}
