using Microsoft.Data.Sqlite;

namespace Mitschnitt.Core.Storage.Repositories;

/// <summary>Zugriff auf <c>pronunciations</c>.</summary>
public sealed class PronunciationRepository(Database database) : RepositoryBase(database)
{
    private const string Columns = "id, term, spoken, enabled";

    /// <summary>Fügt eine Aussprache ein und gibt ihre ID zurück.</summary>
    public long Add(Pronunciation pronunciation) => Insert(
        "INSERT INTO pronunciations (term, spoken, enabled) VALUES ($term, $spoken, $enabled) RETURNING id;",
        ("$term", pronunciation.Term), ("$spoken", pronunciation.Spoken), ("$enabled", pronunciation.Enabled));

    /// <summary>Liest eine Aussprache oder null.</summary>
    public Pronunciation? Get(long id) => QuerySingle($"SELECT {Columns} FROM pronunciations WHERE id = $id;", Map, ("$id", id));

    /// <summary>Alle Aussprachen nach Begriff.</summary>
    public IReadOnlyList<Pronunciation> List() => Query($"SELECT {Columns} FROM pronunciations ORDER BY term;", Map);

    /// <summary>Eingeschaltete Aussprachen nach Begriff.</summary>
    public IReadOnlyList<Pronunciation> ListEnabled() =>
        Query($"SELECT {Columns} FROM pronunciations WHERE enabled = 1 ORDER BY term;", Map);

    /// <summary>Schreibt alle Felder zurück.</summary>
    public bool Update(Pronunciation pronunciation) => Execute(
        "UPDATE pronunciations SET term = $term, spoken = $spoken, enabled = $enabled WHERE id = $id;",
        ("$term", pronunciation.Term), ("$spoken", pronunciation.Spoken), ("$enabled", pronunciation.Enabled), ("$id", pronunciation.Id)) == 1;

    /// <summary>Löscht eine Aussprache.</summary>
    public bool Delete(long id) => Execute("DELETE FROM pronunciations WHERE id = $id;", ("$id", id)) == 1;

    private static Pronunciation Map(SqliteDataReader reader) => new()
    {
        Id = reader.Long("id"),
        Term = reader.Text("term"),
        Spoken = reader.Text("spoken"),
        Enabled = reader.Bool("enabled"),
    };
}
