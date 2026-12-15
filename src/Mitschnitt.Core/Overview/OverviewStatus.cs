using Mitschnitt.Core.Pipeline;

namespace Mitschnitt.Core.Overview;

/// <summary>Stand des Überblicks für Übersicht und Kopf der Ansicht (<c>status.get</c>).</summary>
public sealed record OverviewStatus
{
    /// <summary>Überblicks-Lauf nach Zeitplan eingeschaltet.</summary>
    public required bool Enabled { get; init; }

    /// <summary>Wann zuletzt gesammelt wurde, gleich durch welche Laufart.</summary>
    public DateTimeOffset? UpdatedAt { get; init; }

    /// <summary>Nächster Termin.</summary>
    public DateTimeOffset? NextRunAt { get; init; }

    /// <summary>Gesammelte, noch nicht eingeordnete Meldungen.</summary>
    public required int Pending { get; init; }

    /// <summary>Letzter Überblicks-Lauf.</summary>
    public LastRunInfo? LastRun { get; init; }
}
