namespace Mitschnitt.Core.Storage.Repositories;

/// <summary>Zugriff auf <c>source_channels</c>; eine Quelle ohne Zeile gilt für alle Kanäle.</summary>
public sealed class SourceChannelRepository(Database database) : RepositoryBase(database)
{
    /// <summary>Zugeordnete Kanäle je Quelle; Quellen für alle Kanäle fehlen.</summary>
    public IReadOnlyDictionary<long, IReadOnlyList<long>> BySource() =>
        Query("SELECT source_id, channel_id FROM source_channels ORDER BY source_id, channel_id;",
                r => (Source: r.Long("source_id"), Channel: r.Long("channel_id")))
            .GroupBy(r => r.Source)
            .ToDictionary(g => g.Key, IReadOnlyList<long> (g) => [.. g.Select(r => r.Channel)]);

    /// <summary>Zugeordnete Kanäle einer Quelle; leer heißt für alle.</summary>
    public IReadOnlyList<long> ListBySource(long sourceId) => Query(
        "SELECT channel_id FROM source_channels WHERE source_id = $source ORDER BY channel_id;", r => r.Long("channel_id"), ("$source", sourceId));

    /// <summary>Ordnet die Quelle genau diesen Kanälen zu; leer heißt für alle.</summary>
    public void SetForSource(long sourceId, IEnumerable<long> channelIds) => Execute(
        "DELETE FROM source_channels WHERE source_id = $source AND channel_id NOT IN (SELECT value FROM json_each($channels)); " +
        "INSERT OR IGNORE INTO source_channels (source_id, channel_id) SELECT $source, value FROM json_each($channels);",
        ("$source", sourceId), ("$channels", IdList.Format(channelIds)));

    /// <summary>Ordnet dem Kanal genau diese Quellen zu; Zuordnungen zu anderen Kanälen bleiben.</summary>
    public void SetForChannel(long channelId, IEnumerable<long> sourceIds) => Execute(
        "DELETE FROM source_channels WHERE channel_id = $channel AND source_id NOT IN (SELECT value FROM json_each($sources)); " +
        "INSERT OR IGNORE INTO source_channels (source_id, channel_id) SELECT value, $channel FROM json_each($sources);",
        ("$channel", channelId), ("$sources", IdList.Format(sourceIds)));
}
