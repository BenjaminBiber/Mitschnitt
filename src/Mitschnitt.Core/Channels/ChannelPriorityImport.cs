using Mitschnitt.Core.Settings;
using Mitschnitt.Core.Storage;
using Mitschnitt.Core.Storage.Repositories;

namespace Mitschnitt.Core.Channels;

/// <summary>
/// Übernimmt die bisherige Wichtigkeit je Themenbereich (<c>settings.json</c> › <c>areaPriorities</c>) genau einmal in die
/// Kanäle der jeweiligen Vorlage (specs/002-themenkanaele/research.md › K2). Der Vermerk in <c>seed_state</c> entsteht in
/// derselben Transaktion; spätere Änderungen des Hörers werden nie überschrieben.
/// </summary>
public sealed class ChannelPriorityImport(Database database, SettingsStore settings, TimeProvider? time = null)
{
    private const string Marker = "channel-priorities";

    private readonly Database _database = database ?? throw new ArgumentNullException(nameof(database));
    private readonly SettingsStore _settings = settings ?? throw new ArgumentNullException(nameof(settings));
    private readonly TimeProvider _time = time ?? TimeProvider.System;

    /// <summary>Übernimmt die Werte, falls das noch nicht geschehen ist.</summary>
    /// <returns><c>true</c>, wenn die Übernahme in diesem Aufruf stattfand.</returns>
    /// <exception cref="InvalidDataException">Einstellungen und Sicherungskopie sind unlesbar; der nächste Start versucht es erneut.</exception>
    public bool Apply()
    {
        using var connection = _database.Open();
        using var transaction = connection.BeginTransaction();
        int Run(string sql, params (string Name, object? Value)[] parameters)
        {
            using var command = connection.CreateCommand();
            command.Transaction = transaction;
            command.CommandText = sql;
            foreach (var (name, value) in parameters)
            {
                command.Parameters.AddWithValue(name, DbValue.ToParameter(value));
            }

            return command.ExecuteNonQuery();
        }

        Run("CREATE TABLE IF NOT EXISTS seed_state (name TEXT PRIMARY KEY, applied_at TEXT NOT NULL);");
        if (Run("INSERT OR IGNORE INTO seed_state (name, applied_at) VALUES ($name, $at);", ("$name", Marker), ("$at", _time.GetUtcNow())) == 0)
        {
            return false;
        }

        foreach (var (key, priority) in _settings.Load().AreaPriorities)
        {
            Run("UPDATE channels SET priority = $priority WHERE template_key = $key;", ("$priority", Map(priority)), ("$key", key));
        }

        transaction.Commit();
        return true;
    }

    private static ChannelPriority Map(AreaPriority priority) => priority switch
    {
        AreaPriority.Low => ChannelPriority.Low,
        AreaPriority.High => ChannelPriority.High,
        _ => ChannelPriority.Normal,
    };
}
