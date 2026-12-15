using Microsoft.Data.Sqlite;
using Mitschnitt.Core.Interests;
using Mitschnitt.Core.Storage.Repositories;

namespace Mitschnitt.Core.Storage.Seed;

/// <summary>
/// Legt die Startwerte (Vorlagen-Kanäle mit Kacheln aus <see cref="TopicAreas"/>, Aussprache, keine Quellen) beim ersten Start genau einmal an; Kacheln neuer Themenbereiche
/// und später hinzugekommene Aussprache (<see cref="SeedData.LaterPronunciations"/>) trägt er bei bestehenden
/// Installationen einmalig nach. Der Vermerk in
/// <c>seed_state</c> wird in derselben Transaktion geschrieben wie die Daten; spätere Löschungen oder
/// Änderungen durch den Nutzer werden deshalb nie überschrieben.
/// </summary>
public sealed class DatabaseSeeder(Database database, TimeProvider? timeProvider = null)
{
    private const string StartValues = "start-values";
    private const string AreaTiles = "area-tiles";
    private const string LaterPronunciations = "later-pronunciations-1";

    private readonly Database _database = database ?? throw new ArgumentNullException(nameof(database));
    private readonly TimeProvider _timeProvider = timeProvider ?? TimeProvider.System;

    /// <summary>Legt die Startwerte an, falls das noch nicht geschehen ist.</summary>
    /// <returns><c>true</c>, wenn die Startwerte in diesem Aufruf angelegt wurden.</returns>
    public bool Apply()
    {
        using var connection = _database.Open();
        // BEGIN IMMEDIATE sperrt Schreiber sofort: zwei gleichzeitige Starts seeden nicht doppelt.
        Run(connection, "BEGIN IMMEDIATE;");
        try
        {
            Run(connection, "CREATE TABLE IF NOT EXISTS seed_state (name TEXT PRIMARY KEY, applied_at TEXT NOT NULL);");
            if (IsApplied(connection, StartValues))
            {
                // Bestehende Installation: Kacheln der später hinzugekommenen Bereiche und später hinzugekommene
                // Aussprache genau einmal nachtragen.
                var changed = false;
                if (!IsApplied(connection, AreaTiles))
                {
                    InsertTemplates(connection);
                    MarkApplied(connection, AreaTiles);
                    changed = true;
                }

                if (!IsApplied(connection, LaterPronunciations))
                {
                    InsertPronunciations(connection, SeedData.LaterPronunciations);
                    MarkApplied(connection, LaterPronunciations);
                    changed = true;
                }

                Run(connection, changed ? "COMMIT;" : "ROLLBACK;");
                return false;
            }

            InsertTemplates(connection);
            MarkApplied(connection, AreaTiles);
            MarkApplied(connection, LaterPronunciations);

            InsertPronunciations(connection, SeedData.Pronunciations);
            MarkApplied(connection, StartValues);
            Run(connection, "COMMIT;");
            return true;
        }
        catch
        {
            Run(connection, "ROLLBACK;");
            throw;
        }
    }

    private static bool IsApplied(SqliteConnection connection, string name) =>
        Scalar(connection, "SELECT count(*) FROM seed_state WHERE name = $name;", ("$name", name)) > 0;

    private void MarkApplied(SqliteConnection connection, string name) => Run(
        connection,
        "INSERT INTO seed_state (name, applied_at) VALUES ($name, $at);",
        ("$name", name), ("$at", _timeProvider.GetUtcNow()));

    /// <summary>
    /// Legt fehlende Vorlagen-Kanäle (pausiert; die Ersteinrichtung schaltet die gewählten ein) und ihre Kacheln an. Gibt es
    /// schon ein gleichnamiges Thema des Nutzers, bleibt es unberührt und die Kachel entfällt.
    /// </summary>
    private void InsertTemplates(SqliteConnection connection)
    {
        foreach (var template in TopicAreas.All)
        {
            Run(
                connection,
                "INSERT INTO channels (name, perspective, template_key, active, position, created_at) " +
                "SELECT $name, $perspective, $key, 0, (SELECT ifnull(max(position), 0) + 1 FROM channels), $at " +
                "WHERE NOT EXISTS (SELECT 1 FROM channels WHERE template_key = $key OR name = $name);",
                ("$name", template.Name), ("$perspective", template.Audience), ("$key", template.Key), ("$at", _timeProvider.GetUtcNow()));
            foreach (var (name, description) in template.Tiles)
            {
                Run(
                    connection,
                    "INSERT INTO interests (channel_id, name, description, predefined) SELECT c.id, $name, $description, 1 FROM channels c " +
                    "WHERE c.template_key = $key AND NOT EXISTS (SELECT 1 FROM interests WHERE name = $name COLLATE NOCASE);",
                    ("$name", name), ("$description", description), ("$key", template.Key));
            }
        }
    }

    /// <summary>Legt fehlende Aussprache an; ein Eintrag mit demselben Begriff bleibt, wie der Nutzer ihn hat.</summary>
    private static void InsertPronunciations(SqliteConnection connection, IEnumerable<Pronunciation> entries)
    {
        foreach (var pronunciation in entries)
        {
            Run(
                connection,
                "INSERT OR IGNORE INTO pronunciations (term, spoken, enabled) VALUES ($term, $spoken, $enabled);",
                ("$term", pronunciation.Term), ("$spoken", pronunciation.Spoken), ("$enabled", pronunciation.Enabled));
        }
    }

    private static void Run(SqliteConnection connection, string sql, params (string Name, object? Value)[] parameters)
    {
        using var command = Create(connection, sql, parameters);
        command.ExecuteNonQuery();
    }

    private static long Scalar(SqliteConnection connection, string sql, params (string Name, object? Value)[] parameters)
    {
        using var command = Create(connection, sql, parameters);
        return Convert.ToInt64(command.ExecuteScalar(), System.Globalization.CultureInfo.InvariantCulture);
    }

    private static SqliteCommand Create(SqliteConnection connection, string sql, (string Name, object? Value)[] parameters)
    {
        var command = connection.CreateCommand();
        command.CommandText = sql;
        foreach (var (name, value) in parameters)
        {
            command.Parameters.AddWithValue(name, DbValue.ToParameter(value));
        }

        return command;
    }
}
