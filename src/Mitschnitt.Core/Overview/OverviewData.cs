namespace Mitschnitt.Core.Overview;

/// <summary>Antwort von <c>overview.get</c>.</summary>
/// <param name="Enabled">Überblicks-Lauf nach Zeitplan eingeschaltet.</param>
/// <param name="UpdatedAt">Wann zuletzt gesammelt wurde.</param>
/// <param name="NextRunAt">Nächster Termin.</param>
/// <param name="Pending">Gesammelte, noch nicht eingeordnete Meldungen.</param>
/// <param name="Channels">Alle Kanäle in Anzeigereihenfolge.</param>
public sealed record OverviewData(
    bool Enabled, DateTimeOffset? UpdatedAt, DateTimeOffset? NextRunAt, int Pending, IReadOnlyList<OverviewChannel> Channels);
