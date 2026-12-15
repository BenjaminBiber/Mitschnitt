namespace Mitschnitt.Core.Storage.Repositories;

/// <summary>Zeile aus <c>runs</c> – ein Lauf.</summary>
public sealed record Run
{
    /// <summary>ID; 0 vor dem Einfügen.</summary>
    public long Id { get; init; }

    /// <summary>Laufart.</summary>
    public RunKind Kind { get; init; } = RunKind.Podcast;

    /// <summary>Auslöser.</summary>
    public required RunTrigger Trigger { get; init; }

    /// <summary>Termin, zu dem der Lauf gehört.</summary>
    public DateTimeOffset? ScheduledFor { get; init; }

    /// <summary>Gesammelt wird ab diesem Zeitpunkt.</summary>
    public required DateTimeOffset CollectSince { get; init; }

    /// <summary>Zustand.</summary>
    public RunStatus Status { get; init; } = RunStatus.Running;

    /// <summary>Beginn.</summary>
    public required DateTimeOffset StartedAt { get; init; }

    /// <summary>Ende.</summary>
    public DateTimeOffset? FinishedAt { get; init; }

    /// <summary>Version des <c>claude</c>-Programms.</summary>
    public string? ClaudeCliVersion { get; init; }

    /// <summary>Verwendetes Claude-Profil.</summary>
    public string? ClaudeProfile { get; init; }

    /// <summary>JSON-Liste der Hinweise.</summary>
    public string Notes { get; init; } = "[]";
}
