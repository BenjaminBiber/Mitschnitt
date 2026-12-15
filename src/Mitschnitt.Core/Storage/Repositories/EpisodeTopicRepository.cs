using Microsoft.Data.Sqlite;

namespace Mitschnitt.Core.Storage.Repositories;

/// <summary>Zugriff auf <c>episode_topics</c>.</summary>
public sealed class EpisodeTopicRepository(Database database) : RepositoryBase(database)
{
    private const string Columns =
        "id, episode_id, candidate_id, position, is_main, is_showcase, is_update, update_of_episode_id, is_tip, title, summary, facts, " +
        "background, open_questions, links, source_urls, image_url, suggestion, channel_id, channel_name, depth";

    /// <summary>Fügt einen Themenbeitrag ein und gibt seine ID zurück.</summary>
    public long Add(EpisodeTopic topic) => Insert(
        "INSERT INTO episode_topics (episode_id, candidate_id, position, is_main, is_showcase, is_update, update_of_episode_id, is_tip, title, summary, " +
        "facts, background, open_questions, links, source_urls, image_url, suggestion, channel_id, channel_name, depth) VALUES ($episode, $candidate, $position, $main, $showcase, " +
        "$update, $updateOf, $tip, $title, $summary, $facts, $background, $questions, $links, $sources, $image, $suggestion, $channel, $channelName, $depth) RETURNING id;",
        ("$episode", topic.EpisodeId), ("$candidate", topic.CandidateId), ("$position", topic.Position), ("$main", topic.IsMain),
        ("$showcase", topic.IsShowcase), ("$update", topic.IsUpdate), ("$updateOf", topic.UpdateOfEpisodeId), ("$tip", topic.IsTip),
        ("$title", topic.Title), ("$summary", topic.Summary), ("$facts", topic.Facts), ("$background", topic.Background),
        ("$questions", topic.OpenQuestions),
        ("$links", topic.Links), ("$sources", topic.SourceUrls), ("$image", topic.ImageUrl), ("$suggestion", topic.Suggestion),
        ("$channel", topic.ChannelId), ("$channelName", topic.ChannelName), ("$depth", topic.Depth));

    /// <summary>Speichert das Ergebnis der Analyse eines Themenbeitrags.</summary>
    public bool SetAnalysis(long id, string summary, string facts, string background, string openQuestions, string links, string sourceUrls,
        string? imageUrl) => Execute(
        "UPDATE episode_topics SET summary = $summary, facts = $facts, background = $background, open_questions = $questions, links = $links, source_urls = $sources, " +
        "image_url = $image WHERE id = $id;",
        ("$summary", summary), ("$facts", facts), ("$background", background), ("$questions", openQuestions), ("$links", links), ("$sources", sourceUrls),
        ("$image", imageUrl), ("$id", id)) == 1;

    /// <summary>Setzt den Einsatzvorschlag (JSON) eines Themenbeitrags; null entfernt ihn.</summary>
    public bool SetSuggestion(long id, string? suggestion) => Execute(
        "UPDATE episode_topics SET suggestion = $suggestion WHERE id = $id;", ("$suggestion", suggestion), ("$id", id)) == 1;

    /// <summary>Entfernt einen Themenbeitrag aus seiner Folge (verworfenes Thema).</summary>
    public bool Delete(long id) => Execute("DELETE FROM episode_topics WHERE id = $id;", ("$id", id)) == 1;

    /// <summary>Liest einen Themenbeitrag oder null.</summary>
    public EpisodeTopic? Get(long id) => QuerySingle($"SELECT {Columns} FROM episode_topics WHERE id = $id;", Map, ("$id", id));

    /// <summary>Themenbeiträge einer Folge nach Position.</summary>
    public IReadOnlyList<EpisodeTopic> ListByEpisode(long episodeId) =>
        Query($"SELECT {Columns} FROM episode_topics WHERE episode_id = $episode ORDER BY position;", Map, ("$episode", episodeId));

    /// <summary>Themenbeiträge zu einem Kandidaten über alle Folgen.</summary>
    public IReadOnlyList<EpisodeTopic> ListByCandidate(long candidateId) =>
        Query($"SELECT {Columns} FROM episode_topics WHERE candidate_id = $candidate ORDER BY id;", Map, ("$candidate", candidateId));

    /// <summary>Themenbeiträge mit Kandidat aus Folgen, die ab <paramref name="since"/> entstanden sind (behandelte Themen).</summary>
    public IReadOnlyList<EpisodeTopic> ListCoveredSince(DateTimeOffset since) => Query(
        $"SELECT {string.Join(", ", Columns.Split(", ").Select(c => "t." + c))} FROM episode_topics t JOIN episodes e ON e.id = t.episode_id " +
        "WHERE t.candidate_id IS NOT NULL AND e.created_at >= $since ORDER BY t.id;", Map, ("$since", since));

    /// <summary>Zahl der Themenbeiträge je Folge; Folgen ohne Beitrag fehlen.</summary>
    public IReadOnlyDictionary<long, int> CountByEpisode() =>
        Query("SELECT episode_id, COUNT(*) AS count FROM episode_topics GROUP BY episode_id;", r => (Id: r.Long("episode_id"), Count: r.Int("count")))
            .ToDictionary(r => r.Id, r => r.Count);

    private static EpisodeTopic Map(SqliteDataReader reader) => new()
    {
        Id = reader.Long("id"),
        EpisodeId = reader.Long("episode_id"),
        CandidateId = reader.LongOrNull("candidate_id"),
        Position = reader.Int("position"),
        IsMain = reader.Bool("is_main"),
        IsShowcase = reader.Bool("is_showcase"),
        IsUpdate = reader.Bool("is_update"),
        UpdateOfEpisodeId = reader.LongOrNull("update_of_episode_id"),
        IsTip = reader.Bool("is_tip"),
        Title = reader.Text("title"),
        Summary = reader.Text("summary"),
        Facts = reader.Text("facts"),
        Background = reader.Text("background"),
        OpenQuestions = reader.Text("open_questions"),
        Links = reader.Text("links"),
        SourceUrls = reader.Text("source_urls"),
        ImageUrl = reader.TextOrNull("image_url"),
        Suggestion = reader.TextOrNull("suggestion"),
        ChannelId = reader.LongOrNull("channel_id"),
        ChannelName = reader.TextOrNull("channel_name"),
        Depth = reader.Enum<TopicDepth>("depth"),
    };
}
