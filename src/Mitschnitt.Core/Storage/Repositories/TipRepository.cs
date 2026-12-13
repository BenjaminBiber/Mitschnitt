using Microsoft.Data.Sqlite;

namespace Mitschnitt.Core.Storage.Repositories;

/// <summary>Zugriff auf <c>tips</c>.</summary>
public sealed class TipRepository(Database database) : RepositoryBase(database)
{
    private const string Columns = "id, url, note, status, episode_id, reason, created_at";

    /// <summary>Fügt einen Tipp ein und gibt seine ID zurück.</summary>
    public long Add(Tip tip) => Insert(
        "INSERT INTO tips (url, note, status, episode_id, reason, created_at) VALUES ($url, $note, $status, $episode, $reason, $created) RETURNING id;",
        ("$url", tip.Url), ("$note", tip.Note), ("$status", tip.Status), ("$episode", tip.EpisodeId), ("$reason", tip.Reason),
        ("$created", tip.CreatedAt));

    /// <summary>Liest einen Tipp oder null.</summary>
    public Tip? Get(long id) => QuerySingle($"SELECT {Columns} FROM tips WHERE id = $id;", Map, ("$id", id));

    /// <summary>Alle Tipps, neueste zuerst.</summary>
    public IReadOnlyList<Tip> List() => Query($"SELECT {Columns} FROM tips ORDER BY created_at DESC, id DESC;", Map);

    /// <summary>Offene Tipps, älteste zuerst.</summary>
    public IReadOnlyList<Tip> ListOpen() => Query($"SELECT {Columns} FROM tips WHERE status = 'OPEN' ORDER BY created_at, id;", Map);

    /// <summary>Markiert einen offenen Tipp als in <paramref name="episodeId"/> übernommen.</summary>
    public bool MarkTaken(long id, long episodeId) => Execute(
        "UPDATE tips SET status = 'TAKEN', episode_id = $episode WHERE id = $id AND status = 'OPEN';",
        ("$episode", episodeId), ("$id", id)) == 1;

    /// <summary>Lehnt einen offenen Tipp mit Grund ab.</summary>
    public bool MarkRejected(long id, string reason) => Execute(
        "UPDATE tips SET status = 'REJECTED', reason = $reason WHERE id = $id AND status = 'OPEN';",
        ("$reason", reason), ("$id", id)) == 1;

    /// <summary>Löscht einen Tipp, solange er offen ist.</summary>
    public bool DeleteOpen(long id) => Execute("DELETE FROM tips WHERE id = $id AND status = 'OPEN';", ("$id", id)) == 1;

    private static Tip Map(SqliteDataReader reader) => new()
    {
        Id = reader.Long("id"),
        Url = reader.Text("url"),
        Note = reader.TextOrNull("note"),
        Status = reader.Enum<TipStatus>("status"),
        EpisodeId = reader.LongOrNull("episode_id"),
        Reason = reader.TextOrNull("reason"),
        CreatedAt = reader.Time("created_at"),
    };
}
