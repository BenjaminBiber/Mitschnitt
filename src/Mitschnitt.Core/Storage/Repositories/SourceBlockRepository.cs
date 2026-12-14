using Microsoft.Data.Sqlite;

namespace Mitschnitt.Core.Storage.Repositories;

/// <summary>Zugriff auf <c>source_blocks</c>; Werte kommen bereits normalisiert an.</summary>
public sealed class SourceBlockRepository(Database database) : RepositoryBase(database)
{
    private const string Columns = "id, kind, value, created_at";

    /// <summary>Fügt eine Sperre ein und gibt ihre ID zurück; null, wenn es sie schon gibt.</summary>
    public long? Add(SourceBlock block) => Scalar(
        "INSERT OR IGNORE INTO source_blocks (kind, value, created_at) VALUES ($kind, $value, $created) RETURNING id;",
        ("$kind", block.Kind), ("$value", block.Value), ("$created", block.CreatedAt)) as long?;

    /// <summary>Liest eine Sperre oder null.</summary>
    public SourceBlock? Get(long id) => QuerySingle($"SELECT {Columns} FROM source_blocks WHERE id = $id;", Map, ("$id", id));

    /// <summary>Alle Sperren nach Art und Wert.</summary>
    public IReadOnlyList<SourceBlock> List() => Query($"SELECT {Columns} FROM source_blocks ORDER BY kind, value;", Map);

    /// <summary>Hebt eine Sperre auf.</summary>
    public bool Delete(long id) => Execute("DELETE FROM source_blocks WHERE id = $id;", ("$id", id)) == 1;

    private static SourceBlock Map(SqliteDataReader reader) => new()
    {
        Id = reader.Long("id"),
        Kind = reader.Enum<SourceBlockKind>("kind"),
        Value = reader.Text("value"),
        CreatedAt = reader.Time("created_at"),
    };
}
