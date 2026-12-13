using Microsoft.Data.Sqlite;

namespace Mitschnitt.Core.Storage;

/// <summary>
/// Zugang zur SQLite-Datenbank <c>mitschnitt.db</c>: öffnet Verbindungen mit eingeschalteten Fremdschlüsseln
/// und bringt das Schema beim Initialisieren per WAL und Migrationen auf den neuesten Stand.
/// </summary>
public sealed class Database
{
    private readonly string _connectionString;

    /// <summary>Erstellt den Zugang zu der Datenbankdatei unter <paramref name="path"/>.</summary>
    public Database(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        Path = path;
        _connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = path,
            Mode = SqliteOpenMode.ReadWriteCreate,
            ForeignKeys = true,
            Pooling = false,
        }.ToString();
    }

    /// <summary>Pfad der Datenbankdatei.</summary>
    public string Path { get; }

    /// <summary>Schaltet WAL ein und spielt alle offenen Migrationen ein.</summary>
    /// <returns>Schemaversion nach dem Einspielen.</returns>
    public int Initialize()
    {
        using var connection = Open();
        using (var command = connection.CreateCommand())
        {
            command.CommandText = "PRAGMA journal_mode = WAL;";
            command.ExecuteNonQuery();
        }

        return new MigrationRunner().Migrate(connection);
    }

    /// <summary>Öffnet eine neue Verbindung; Fremdschlüssel sind eingeschaltet.</summary>
    public SqliteConnection Open()
    {
        var connection = new SqliteConnection(_connectionString);
        connection.Open();
        return connection;
    }
}
