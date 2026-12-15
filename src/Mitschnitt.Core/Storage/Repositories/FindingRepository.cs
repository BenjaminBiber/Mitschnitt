using Microsoft.Data.Sqlite;

namespace Mitschnitt.Core.Storage.Repositories;

/// <summary>Zugriff auf <c>findings</c>.</summary>
public sealed class FindingRepository(Database database) : RepositoryBase(database)
{
    private const string Columns =
        "id, source_id, external_id, url, title, text, author, published_at, engagement, fetch_path, image_url, candidate_id, first_seen_at, channel_id";

    /// <summary>
    /// Fügt ein Fundstück ein, falls (Quelle, Kennung) noch unbekannt ist.
    /// </summary>
    /// <returns>Neue ID oder null, wenn das Fundstück schon existiert.</returns>
    public long? AddIfNew(Finding finding) => (long?)Scalar(
        "INSERT INTO findings (source_id, external_id, url, title, text, author, published_at, engagement, fetch_path, image_url, candidate_id, first_seen_at, channel_id) " +
        "VALUES ($source, $external, $url, $title, $text, $author, $published, $engagement, $path, $image, $candidate, $seen, $channel) " +
        "ON CONFLICT DO NOTHING RETURNING id;",
        ("$source", finding.SourceId), ("$external", finding.ExternalId), ("$url", finding.Url), ("$title", finding.Title),
        ("$text", finding.Text), ("$author", finding.Author), ("$published", finding.PublishedAt), ("$engagement", finding.Engagement),
        ("$path", finding.FetchPath), ("$image", finding.ImageUrl), ("$candidate", finding.CandidateId), ("$seen", finding.FirstSeenAt), ("$channel", finding.ChannelId));

    /// <summary>Liest ein Fundstück oder null.</summary>
    public Finding? Get(long id) => QuerySingle($"SELECT {Columns} FROM findings WHERE id = $id;", Map, ("$id", id));

    /// <summary>Fundstück nach (Quelle, Kennung) oder null; <paramref name="sourceId"/> null für Tipps.</summary>
    public Finding? Find(long? sourceId, string externalId) => QuerySingle(
        $"SELECT {Columns} FROM findings WHERE ifnull(source_id, 0) = ifnull($source, 0) AND external_id = $external;", Map,
        ("$source", sourceId), ("$external", externalId));

    /// <summary>Fundstücke eines Kandidaten.</summary>
    public IReadOnlyList<Finding> ListByCandidate(long candidateId) =>
        Query($"SELECT {Columns} FROM findings WHERE candidate_id = $candidate ORDER BY id;", Map, ("$candidate", candidateId));

    /// <summary>Fundstücke ohne Kandidat, die ab <paramref name="since"/> erstmals gesehen wurden.</summary>
    public IReadOnlyList<Finding> ListUnassignedSince(DateTimeOffset since) =>
        Query($"SELECT {Columns} FROM findings WHERE candidate_id IS NULL AND first_seen_at >= $since ORDER BY id;", Map, ("$since", since));

    /// <summary>Ordnet ein Fundstück einem Kandidaten zu.</summary>
    public bool AssignCandidate(long id, long? candidateId) =>
        Execute("UPDATE findings SET candidate_id = $candidate WHERE id = $id;", ("$candidate", candidateId), ("$id", id)) == 1;

    /// <summary>
    /// Löscht Fundstücke, die vor <paramref name="cutoff"/> erstmals gesehen wurden und an keine Folge gebunden sind.
    /// </summary>
    /// <returns>Zahl gelöschter Fundstücke.</returns>
    public int DeleteOlderThan(DateTimeOffset cutoff) => Execute(
        "DELETE FROM findings WHERE first_seen_at < $cutoff AND (candidate_id IS NULL OR candidate_id NOT IN " +
        "(SELECT candidate_id FROM episode_topics WHERE candidate_id IS NOT NULL));",
        ("$cutoff", cutoff));

    /// <summary>Abrufweg des zuletzt gesehenen Fundstücks je Quelle.</summary>
    public IReadOnlyDictionary<long, FetchPath> LatestFetchPathBySource() =>
        Query(
            "SELECT f.source_id, f.fetch_path FROM findings f WHERE f.source_id IS NOT NULL AND f.id = " +
            "(SELECT g.id FROM findings g WHERE g.source_id = f.source_id ORDER BY g.first_seen_at DESC, g.id DESC LIMIT 1);",
            r => (Id: r.Long("source_id"), Path: r.Enum<FetchPath>("fetch_path")))
            .ToDictionary(r => r.Id, r => r.Path);

    private static Finding Map(SqliteDataReader reader) => new()
    {
        Id = reader.Long("id"),
        SourceId = reader.LongOrNull("source_id"),
        ExternalId = reader.Text("external_id"),
        Url = reader.Text("url"),
        Title = reader.Text("title"),
        Text = reader.Text("text"),
        Author = reader.TextOrNull("author"),
        PublishedAt = reader.TimeOrNull("published_at"),
        Engagement = reader.LongOrNull("engagement"),
        FetchPath = reader.Enum<FetchPath>("fetch_path"),
        ImageUrl = reader.TextOrNull("image_url"),
        CandidateId = reader.LongOrNull("candidate_id"),
        FirstSeenAt = reader.Time("first_seen_at"),
        ChannelId = reader.LongOrNull("channel_id"),
    };
}
