using Microsoft.Data.Sqlite;
using Mitschnitt.Core.Storage.Repositories;

namespace Mitschnitt.Core.Storage.Seed;

/// <summary>
/// Legt die Startwerte aus <see cref="SeedData"/> beim ersten Start genau einmal an. Der Vermerk in
/// <c>seed_state</c> wird in derselben Transaktion geschrieben wie die Daten; spätere Löschungen oder
/// Änderungen durch den Nutzer werden deshalb nie überschrieben.
/// </summary>
public sealed class DatabaseSeeder(Database database, TimeProvider? timeProvider = null)
{
    private const string StartValues = "start-values";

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
            if (Scalar(connection, "SELECT count(*) FROM seed_state WHERE name = $name;", ("$name", StartValues)) > 0)
            {
                Run(connection, "ROLLBACK;");
                return false;
            }

            foreach (var interest in SeedData.Interests)
            {
                Run(
                    connection,
                    "INSERT OR IGNORE INTO interests (name, description, predefined, selected, weight) VALUES ($name, $description, $predefined, $selected, $weight);",
                    ("$name", interest.Name), ("$description", interest.Description), ("$predefined", interest.Predefined),
                    ("$selected", interest.Selected), ("$weight", interest.Weight));
            }

            foreach (var source in SeedData.Sources)
            {
                Run(
                    connection,
                    "INSERT OR IGNORE INTO sources (type, value, label, is_showcase_source, enabled) VALUES ($type, $value, $label, $showcase, $enabled);",
                    ("$type", source.Type), ("$value", source.Value), ("$label", source.Label),
                    ("$showcase", source.IsShowcaseSource), ("$enabled", source.Enabled));
            }

            foreach (var pronunciation in SeedData.Pronunciations)
            {
                Run(
                    connection,
                    "INSERT OR IGNORE INTO pronunciations (term, spoken, enabled) VALUES ($term, $spoken, $enabled);",
                    ("$term", pronunciation.Term), ("$spoken", pronunciation.Spoken), ("$enabled", pronunciation.Enabled));
            }

            Run(
                connection,
                "INSERT INTO seed_state (name, applied_at) VALUES ($name, $at);",
                ("$name", StartValues), ("$at", _timeProvider.GetUtcNow()));
            Run(connection, "COMMIT;");
            return true;
        }
        catch
        {
            Run(connection, "ROLLBACK;");
            throw;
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
