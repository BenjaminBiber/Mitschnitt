using Microsoft.Data.Sqlite;

namespace Mitschnitt.Core.Storage.Repositories;

/// <summary>Zugriff auf <c>channel_items</c>.</summary>
public sealed class ChannelItemRepository(Database database) : RepositoryBase(database)
{
    private const string Columns = "id, channel_id, candidate_id, score, interest_ids, scored_at";

    /// <summary>Speichert die Einordnung; eine frühere derselben Meldung in denselben Kanal wird ersetzt.</summary>
    public long Upsert(ChannelItem item) => Insert(
        "INSERT INTO channel_items (channel_id, candidate_id, score, interest_ids, scored_at) VALUES ($channel, $candidate, $score, $interests, $at) " +
        "ON CONFLICT (channel_id, candidate_id) DO UPDATE SET score = excluded.score, interest_ids = excluded.interest_ids, " +
        "scored_at = excluded.scored_at RETURNING id;",
        ("$channel", item.ChannelId), ("$candidate", item.CandidateId), ("$score", item.Score), ("$interests", IdList.Format(item.InterestIds)),
        ("$at", item.ScoredAt));

    /// <summary>Einordnungen einer Meldung.</summary>
    public IReadOnlyList<ChannelItem> ListByCandidate(long candidateId) =>
        Query($"SELECT {Columns} FROM channel_items WHERE candidate_id = $candidate ORDER BY channel_id;", Map, ("$candidate", candidateId));

    /// <summary>Einordnungen eines Kanals ab <paramref name="minScore"/>, deren Meldung ab <paramref name="since"/> erschien oder gesehen wurde.</summary>
    public IReadOnlyList<ChannelItem> ListFresh(long channelId, int minScore, DateTimeOffset since) => Query(
        $"SELECT {Columns} FROM channel_items i WHERE i.channel_id = $channel AND i.score >= $min AND EXISTS (SELECT 1 FROM findings f " +
        "WHERE f.candidate_id = i.candidate_id AND ifnull(f.published_at, f.first_seen_at) >= $since) ORDER BY i.score DESC, i.id DESC;",
        Map, ("$channel", channelId), ("$min", minScore), ("$since", since));

    private static ChannelItem Map(SqliteDataReader reader) => new()
    {
        Id = reader.Long("id"),
        ChannelId = reader.Long("channel_id"),
        CandidateId = reader.Long("candidate_id"),
        Score = reader.Int("score"),
        InterestIds = IdList.Parse(reader.Text("interest_ids")),
        ScoredAt = reader.Time("scored_at"),
    };
}
