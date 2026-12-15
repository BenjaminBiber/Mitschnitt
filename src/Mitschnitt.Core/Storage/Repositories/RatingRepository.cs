using Microsoft.Data.Sqlite;

namespace Mitschnitt.Core.Storage.Repositories;

/// <summary>Zugriff auf <c>ratings</c>.</summary>
public sealed class RatingRepository(Database database) : RepositoryBase(database)
{
    private const string Columns = "id, episode_topic_id, value, reason, applied_delta, rated_at";

    /// <summary>Legt die Bewertung eines Themenbeitrags an oder ersetzt sie; gibt die ID zurück.</summary>
    public long Upsert(Rating rating) => Insert(
        "INSERT INTO ratings (episode_topic_id, value, reason, applied_delta, rated_at) VALUES ($topic, $value, $reason, $delta, $rated) " +
        "ON CONFLICT (episode_topic_id) DO UPDATE SET value = excluded.value, reason = excluded.reason, " +
        "applied_delta = excluded.applied_delta, rated_at = excluded.rated_at RETURNING id;",
        ("$topic", rating.EpisodeTopicId), ("$value", rating.Value), ("$reason", rating.Reason), ("$delta", rating.AppliedDelta),
        ("$rated", rating.RatedAt));

    /// <summary>Bewertung eines Themenbeitrags oder null.</summary>
    public Rating? GetByEpisodeTopic(long episodeTopicId) =>
        QuerySingle($"SELECT {Columns} FROM ratings WHERE episode_topic_id = $topic;", Map, ("$topic", episodeTopicId));

    /// <summary>Bewertungen aller Themenbeiträge einer Folge.</summary>
    public IReadOnlyList<Rating> ListByEpisode(long episodeId) => Query(
        "SELECT r.id, r.episode_topic_id, r.value, r.reason, r.applied_delta, r.rated_at FROM ratings r " +
        "JOIN episode_topics t ON t.id = r.episode_topic_id WHERE t.episode_id = $episode ORDER BY t.position;",
        Map, ("$episode", episodeId));

    /// <summary>Titel, Wert und Grund der letzten <paramref name="count"/> Bewertungen, neueste zuerst.</summary>
    public IReadOnlyList<RatedTopic> ListRecent(int count) => Query(
        "SELECT t.title, r.value, r.reason FROM ratings r JOIN episode_topics t ON t.id = r.episode_topic_id " +
        "ORDER BY r.rated_at DESC, r.id DESC LIMIT $count;",
        r => new RatedTopic(r.Text("title"), r.Enum<RatingValue>("value"), r.TextOrNull("reason")), ("$count", count));

    /// <summary>
    /// Wie <see cref="ListRecent"/>, aber nur Bewertungen zu Meldungen des Kanals, aus Folgen wie aus dem Überblick.
    /// Themenbeiträge ohne jede Kanalzuordnung (ältere Folgen) zählen überall.
    /// </summary>
    public IReadOnlyList<RatedTopic> ListRecentForChannel(long channelId, int count) => Query(
        "SELECT title, value, reason FROM (" +
        "SELECT t.title, r.value, r.reason, r.rated_at FROM ratings r JOIN episode_topics t ON t.id = r.episode_topic_id " +
        "WHERE CASE WHEN t.channel_id IS NOT NULL THEN t.channel_id = $channel ELSE " +
        "EXISTS (SELECT 1 FROM channel_items i WHERE i.candidate_id = t.candidate_id AND i.channel_id = $channel) " +
        "OR NOT EXISTS (SELECT 1 FROM channel_items i WHERE i.candidate_id = t.candidate_id) END " +
        "UNION ALL SELECT title, value, reason, rated_at FROM item_ratings WHERE channel_id = $channel) " +
        "ORDER BY rated_at DESC LIMIT $count;",
        r => new RatedTopic(r.Text("title"), r.Enum<RatingValue>("value"), r.TextOrNull("reason")), ("$channel", channelId), ("$count", count));

    /// <summary>Entfernt die Bewertung eines Themenbeitrags.</summary>
    public bool DeleteByEpisodeTopic(long episodeTopicId) =>
        Execute("DELETE FROM ratings WHERE episode_topic_id = $topic;", ("$topic", episodeTopicId)) == 1;

    private static Rating Map(SqliteDataReader reader) => new()
    {
        Id = reader.Long("id"),
        EpisodeTopicId = reader.Long("episode_topic_id"),
        Value = reader.Enum<RatingValue>("value"),
        Reason = reader.TextOrNull("reason"),
        AppliedDelta = reader.Text("applied_delta"),
        RatedAt = reader.Time("rated_at"),
    };
}
