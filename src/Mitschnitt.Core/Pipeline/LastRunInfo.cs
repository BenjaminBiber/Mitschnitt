using Mitschnitt.Core.Storage.Repositories;

namespace Mitschnitt.Core.Pipeline;

/// <summary>Zuletzt begonnener Lauf für Kopfzeile und Übersicht.</summary>
public sealed record LastRunInfo
{
    /// <summary>Lauf.</summary>
    public required long Id { get; init; }

    /// <summary>Zustand wie <c>runs.status</c>.</summary>
    public required string Status { get; init; }

    /// <summary>Beginn.</summary>
    public required DateTimeOffset StartedAt { get; init; }

    /// <summary>Ende.</summary>
    public DateTimeOffset? FinishedAt { get; init; }

    /// <summary>Letzter Hinweis des Laufs, z. B. Ursache eines Abbruchs.</summary>
    public string? Message { get; init; }

    /// <summary>Entstandene Folge oder null.</summary>
    public long? EpisodeId { get; init; }

    /// <summary>Überträgt einen Lauf.</summary>
    public static LastRunInfo From(Run run, long? episodeId)
    {
        ArgumentNullException.ThrowIfNull(run);
        return new LastRunInfo
        {
            Id = run.Id,
            Status = DbValue.FromEnum(run.Status),
            StartedAt = run.StartedAt,
            FinishedAt = run.FinishedAt,
            Message = RunNotes.Read(run.Notes).LastOrDefault(),
            EpisodeId = episodeId,
        };
    }
}
