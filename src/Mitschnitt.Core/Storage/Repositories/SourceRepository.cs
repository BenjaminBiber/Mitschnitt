using Microsoft.Data.Sqlite;

namespace Mitschnitt.Core.Storage.Repositories;

/// <summary>Zugriff auf <c>sources</c>.</summary>
public sealed class SourceRepository(Database database) : RepositoryBase(database)
{
    private const string Columns = "id, type, value, label, is_showcase_source, enabled, cursor, last_fetched_at, last_error, last_success_at, created_at";

    /// <summary>Fügt eine Quelle ein und gibt ihre ID zurück.</summary>
    public long Add(Source source) => Insert(
        "INSERT INTO sources (type, value, label, is_showcase_source, enabled, cursor, last_fetched_at, last_error, last_success_at, created_at) " +
        "VALUES ($type, $value, $label, $showcase, $enabled, $cursor, $fetched, $error, $success, $created) RETURNING id;",
        Parameters(source));

    /// <summary>Liest eine Quelle oder null.</summary>
    public Source? Get(long id) => QuerySingle($"SELECT {Columns} FROM sources WHERE id = $id;", Map, ("$id", id));

    /// <summary>Alle Quellen nach ID.</summary>
    public IReadOnlyList<Source> List() => Query($"SELECT {Columns} FROM sources ORDER BY id;", Map);

    /// <summary>Eingeschaltete Quellen nach ID.</summary>
    public IReadOnlyList<Source> ListEnabled() => Query($"SELECT {Columns} FROM sources WHERE enabled = 1 ORDER BY id;", Map);

    /// <summary>Schreibt alle Felder der Quelle zurück.</summary>
    public bool Update(Source source) => Execute(
        "UPDATE sources SET type = $type, value = $value, label = $label, is_showcase_source = $showcase, enabled = $enabled, " +
        "cursor = $cursor, last_fetched_at = $fetched, last_error = $error, last_success_at = $success, created_at = $created WHERE id = $id;",
        [.. Parameters(source), ("$id", source.Id)]) == 1;

    /// <summary>Hält das Ergebnis eines Abrufs fest.</summary>
    public bool RecordFetch(long id, string? cursor, DateTimeOffset fetchedAt, string? error) => Execute(
        "UPDATE sources SET cursor = $cursor, last_fetched_at = $fetched, last_error = $error, " +
        "last_success_at = CASE WHEN $error IS NULL THEN $fetched ELSE last_success_at END WHERE id = $id;",
        ("$cursor", cursor), ("$fetched", fetchedAt), ("$error", error), ("$id", id)) == 1;

    /// <summary>Löscht eine Quelle; ihre Fundstücke bleiben ohne Quelle erhalten.</summary>
    public bool Delete(long id) => Execute("DELETE FROM sources WHERE id = $id;", ("$id", id)) == 1;

    private static (string, object?)[] Parameters(Source source) =>
    [
        ("$type", source.Type), ("$value", source.Value), ("$label", source.Label), ("$showcase", source.IsShowcaseSource),
        ("$enabled", source.Enabled), ("$cursor", source.Cursor), ("$fetched", source.LastFetchedAt), ("$error", source.LastError),
        ("$success", source.LastSuccessAt), ("$created", source.CreatedAt),
    ];

    private static Source Map(SqliteDataReader reader) => new()
    {
        Id = reader.Long("id"),
        Type = reader.Enum<SourceType>("type"),
        Value = reader.Text("value"),
        Label = reader.TextOrNull("label"),
        IsShowcaseSource = reader.Bool("is_showcase_source"),
        Enabled = reader.Bool("enabled"),
        Cursor = reader.TextOrNull("cursor"),
        LastFetchedAt = reader.TimeOrNull("last_fetched_at"),
        LastError = reader.TextOrNull("last_error"),
        LastSuccessAt = reader.TimeOrNull("last_success_at"),
        CreatedAt = reader.TimeOrNull("created_at"),
    };
}
