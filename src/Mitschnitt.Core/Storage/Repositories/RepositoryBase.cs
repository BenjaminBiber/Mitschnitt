using Microsoft.Data.Sqlite;

namespace Mitschnitt.Core.Storage.Repositories;

/// <summary>Gemeinsame Hilfen der Repositories: je Aufruf eine eigene Verbindung, benannte Parameter.</summary>
public abstract class RepositoryBase
{
    private readonly Database _database;

    /// <summary>Erstellt das Repository über <paramref name="database"/>.</summary>
    protected RepositoryBase(Database database)
    {
        ArgumentNullException.ThrowIfNull(database);
        _database = database;
    }

    /// <summary>Führt eine Anweisung aus und gibt die Zahl geänderter Zeilen zurück.</summary>
    protected int Execute(string sql, params (string Name, object? Value)[] parameters)
    {
        using var connection = _database.Open();
        using var command = Create(connection, sql, parameters);
        return command.ExecuteNonQuery();
    }

    /// <summary>Führt eine Abfrage aus und gibt den ersten Wert zurück.</summary>
    protected object? Scalar(string sql, params (string Name, object? Value)[] parameters)
    {
        using var connection = _database.Open();
        using var command = Create(connection, sql, parameters);
        var value = command.ExecuteScalar();
        return value is DBNull ? null : value;
    }

    /// <summary>Führt ein <c>INSERT … RETURNING id</c> aus und gibt die neue ID zurück.</summary>
    protected long Insert(string sql, params (string Name, object? Value)[] parameters) =>
        (long)Scalar(sql, parameters)!;

    /// <summary>Liest alle Zeilen einer Abfrage.</summary>
    protected IReadOnlyList<T> Query<T>(string sql, Func<SqliteDataReader, T> map, params (string Name, object? Value)[] parameters)
    {
        using var connection = _database.Open();
        using var command = Create(connection, sql, parameters);
        using var reader = command.ExecuteReader();
        var rows = new List<T>();
        while (reader.Read())
        {
            rows.Add(map(reader));
        }

        return rows;
    }

    /// <summary>Liest die erste Zeile einer Abfrage oder null.</summary>
    protected T? QuerySingle<T>(string sql, Func<SqliteDataReader, T> map, params (string Name, object? Value)[] parameters)
        where T : class =>
        Query(sql, map, parameters).FirstOrDefault();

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
