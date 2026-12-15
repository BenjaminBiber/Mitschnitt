namespace Mitschnitt.Core.Storage.Repositories;

/// <summary>Liest die Zahlen der Abdeckung aus <c>findings</c> und <c>channel_items</c>.</summary>
public sealed class CoverageRepository(Database database) : RepositoryBase(database)
{
    /// <summary>Fundstücke von Quellen und Suchaufträgen, die ab <paramref name="since"/> erstmals gesehen wurden.</summary>
    public IReadOnlyList<CoverageEntry> ListSince(DateTimeOffset since) => Query(
        "SELECT f.id, f.source_id, f.channel_id AS search_channel_id, c.scored_at, i.channel_id, i.score FROM findings f " +
        "LEFT JOIN candidates c ON c.id = f.candidate_id LEFT JOIN channel_items i ON i.candidate_id = f.candidate_id " +
        "WHERE f.first_seen_at >= $since AND (f.source_id IS NOT NULL OR f.channel_id IS NOT NULL);",
        r => new CoverageEntry(
            r.Long("id"), r.LongOrNull("source_id"), r.LongOrNull("search_channel_id"), r.TimeOrNull("scored_at") is not null,
            r.LongOrNull("channel_id"), (int?)r.LongOrNull("score")),
        ("$since", since));

    /// <summary>Wann eine Quelle zuletzt etwas Neues geliefert hat; Quellen ohne Fundstück fehlen.</summary>
    public IReadOnlyDictionary<long, DateTimeOffset> LastFindingBySource() => Query(
            "SELECT source_id, MAX(first_seen_at) AS last FROM findings WHERE source_id IS NOT NULL GROUP BY source_id;",
            r => (Id: r.Long("source_id"), Last: r.Time("last")))
        .ToDictionary(r => r.Id, r => r.Last);
}
