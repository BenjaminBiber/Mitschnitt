using Mitschnitt.Core.Storage.Repositories;

namespace Mitschnitt.Core.Pipeline;

/// <summary>Auftrag für einen neuen Lauf.</summary>
public sealed record RunRequest
{
    /// <summary>Laufart; sie bestimmt die Schritte.</summary>
    public RunKind Kind { get; init; } = RunKind.Podcast;

    /// <summary>Auslöser.</summary>
    public required RunTrigger Trigger { get; init; }

    /// <summary>Gesammelt wird ab diesem Zeitpunkt.</summary>
    public required DateTimeOffset CollectSince { get; init; }

    /// <summary>Termin, zu dem der Lauf gehört.</summary>
    public DateTimeOffset? ScheduledFor { get; init; }
}
