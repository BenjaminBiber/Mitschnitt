namespace Mitschnitt.Core.Storage.Repositories;

/// <summary>Fundstück im Zeitraum der Abdeckung, je Einordnung in einen Kanal eine Zeile (ohne Einordnung eine mit null).</summary>
/// <param name="FindingId">Fundstück.</param>
/// <param name="SourceId">Quelle; null beim Suchauftrag.</param>
/// <param name="SearchChannelId">Kanal des Suchauftrags; null bei einer Quelle.</param>
/// <param name="Scored">Die Meldung ist eingeordnet.</param>
/// <param name="ChannelId">Kanal der Einordnung.</param>
/// <param name="Score">Punktzahl in diesem Kanal.</param>
public sealed record CoverageEntry(long FindingId, long? SourceId, long? SearchChannelId, bool Scored, long? ChannelId, int? Score);
