using Microsoft.Data.Sqlite;

namespace Mitschnitt.Core.Storage.Repositories;

/// <summary>Zugriff auf <c>item_ratings</c>.</summary>
public sealed class ItemRatingRepository(Database database) : RepositoryBase(database)
{
    /// <summary>Legt die Bewertung einer Meldung an oder ersetzt sie.</summary>
    public void Upsert(ItemRating rating) => Execute(
        "INSERT INTO item_ratings (candidate_id, channel_id, title, value, applied_delta, reason, rated_at) " +
        "VALUES ($candidate, $channel, $title, $value, $delta, $reason, $rated) ON CONFLICT (candidate_id) DO UPDATE SET " +
        "channel_id = excluded.channel_id, title = excluded.title, value = excluded.value, applied_delta = excluded.applied_delta, " +
        "reason = excluded.reason, rated_at = excluded.rated_at;",
        ("$candidate", rating.CandidateId), ("$channel", rating.ChannelId), ("$title", rating.Title), ("$value", rating.Value),
        ("$delta", rating.AppliedDelta), ("$reason", rating.Reason), ("$rated", rating.RatedAt));

    /// <summary>Bewertung einer Meldung oder null.</summary>
    public ItemRating? Get(long candidateId) => QuerySingle(
        "SELECT candidate_id, channel_id, title, value, applied_delta, reason, rated_at FROM item_ratings WHERE candidate_id = $candidate;",
        Map, ("$candidate", candidateId));

    /// <summary>Entfernt die Bewertung einer Meldung.</summary>
    public bool Delete(long candidateId) =>
        Execute("DELETE FROM item_ratings WHERE candidate_id = $candidate;", ("$candidate", candidateId)) == 1;

    private static ItemRating Map(SqliteDataReader reader) => new()
    {
        CandidateId = reader.Long("candidate_id"),
        ChannelId = reader.LongOrNull("channel_id"),
        Title = reader.Text("title"),
        Value = reader.Enum<RatingValue>("value"),
        AppliedDelta = reader.Text("applied_delta"),
        Reason = reader.TextOrNull("reason"),
        RatedAt = reader.Time("rated_at"),
    };
}
