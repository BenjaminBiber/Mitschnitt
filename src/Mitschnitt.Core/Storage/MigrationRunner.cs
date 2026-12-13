using System.Globalization;
using System.Reflection;
using Microsoft.Data.Sqlite;

namespace Mitschnitt.Core.Storage;

/// <summary>
/// Spielt die eingebetteten Skripte <c>Storage/Migrations/NNNN_name.sql</c> in aufsteigender Reihenfolge ein
/// und vermerkt jede Version in der Tabelle <c>schema_version</c>. Jede Migration läuft in einer eigenen Transaktion.
/// </summary>
public sealed class MigrationRunner
{
    private const string ResourceMarker = ".Storage.Migrations.";

    private readonly IReadOnlyList<Migration> _migrations;

    /// <summary>Verwendet die in <c>Mitschnitt.Core</c> eingebetteten Migrationen.</summary>
    public MigrationRunner()
        : this(LoadEmbedded())
    {
    }

    /// <summary>Verwendet die angegebenen Migrationen (für Tests).</summary>
    public MigrationRunner(IEnumerable<Migration> migrations)
    {
        _migrations = migrations.OrderBy(m => m.Version).ToList();
        var duplicate = _migrations.GroupBy(m => m.Version).FirstOrDefault(g => g.Count() > 1);
        if (duplicate is not null)
        {
            throw new InvalidOperationException($"Migration {duplicate.Key} ist mehrfach vorhanden.");
        }
    }

    /// <summary>Bekannte Migrationen in aufsteigender Reihenfolge.</summary>
    public IReadOnlyList<Migration> Migrations => _migrations;

    /// <summary>Spielt alle Migrationen ein, die noch nicht in <c>schema_version</c> stehen.</summary>
    /// <returns>Höchste eingespielte Version, 0 ohne Migrationen.</returns>
    public int Migrate(SqliteConnection connection)
    {
        Execute(connection, null, """
            CREATE TABLE IF NOT EXISTS schema_version (
                version    INTEGER PRIMARY KEY,
                name       TEXT NOT NULL,
                applied_at TEXT NOT NULL
            );
            """);

        var current = CurrentVersion(connection);
        foreach (var migration in _migrations.Where(m => m.Version > current))
        {
            using var transaction = connection.BeginTransaction();
            Execute(connection, transaction, migration.Sql);
            using (var command = connection.CreateCommand())
            {
                command.Transaction = transaction;
                command.CommandText = "INSERT INTO schema_version (version, name, applied_at) VALUES ($version, $name, $at);";
                command.Parameters.AddWithValue("$version", migration.Version);
                command.Parameters.AddWithValue("$name", migration.Name);
                command.Parameters.AddWithValue("$at", DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture));
                command.ExecuteNonQuery();
            }

            transaction.Commit();
            current = migration.Version;
        }

        return current;
    }

    /// <summary>Liest die höchste eingespielte Version, 0 bei leerer Datenbank.</summary>
    public static int CurrentVersion(SqliteConnection connection)
    {
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT ifnull(max(version), 0) FROM schema_version;";
        return Convert.ToInt32(command.ExecuteScalar(), CultureInfo.InvariantCulture);
    }

    private static void Execute(SqliteConnection connection, SqliteTransaction? transaction, string sql)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = sql;
        command.ExecuteNonQuery();
    }

    private static List<Migration> LoadEmbedded()
    {
        var assembly = typeof(MigrationRunner).Assembly;
        var migrations = new List<Migration>();
        foreach (var resource in assembly.GetManifestResourceNames())
        {
            var marker = resource.IndexOf(ResourceMarker, StringComparison.Ordinal);
            if (marker < 0 || !resource.EndsWith(".sql", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var fileName = resource[(marker + ResourceMarker.Length)..^".sql".Length].TrimStart('_');
            migrations.Add(Migration.Parse(fileName, ReadResource(assembly, resource)));
        }

        return migrations;
    }

    private static string ReadResource(Assembly assembly, string resource)
    {
        using var stream = assembly.GetManifestResourceStream(resource)
            ?? throw new InvalidOperationException($"Ressource {resource} fehlt.");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }
}
