using Microsoft.Data.Sqlite;

namespace Mitschnitt.Core.Storage.Repositories;

/// <summary>Zugriff auf <c>runs</c>.</summary>
public sealed class RunRepository(Database database) : RepositoryBase(database)
{
    private const string Columns =
        "id, trigger, scheduled_for, collect_since, status, started_at, finished_at, claude_cli_version, claude_profile, notes";

    /// <summary>Legt einen Lauf an und gibt seine ID zurück.</summary>
    /// <exception cref="SqliteException">Es gibt schon einen Lauf mit <c>RUNNING</c> oder <c>PAUSED</c>.</exception>
    public long Add(Run run) => Insert(
        "INSERT INTO runs (trigger, scheduled_for, collect_since, status, started_at, finished_at, claude_cli_version, claude_profile, notes) " +
        "VALUES ($trigger, $scheduled, $since, $status, $started, $finished, $version, $profile, $notes) RETURNING id;",
        ("$trigger", run.Trigger), ("$scheduled", run.ScheduledFor), ("$since", run.CollectSince), ("$status", run.Status),
        ("$started", run.StartedAt), ("$finished", run.FinishedAt), ("$version", run.ClaudeCliVersion), ("$profile", run.ClaudeProfile),
        ("$notes", run.Notes));

    /// <summary>Liest einen Lauf oder null.</summary>
    public Run? Get(long id) => QuerySingle($"SELECT {Columns} FROM runs WHERE id = $id;", Map, ("$id", id));

    /// <summary>Der Lauf mit <c>RUNNING</c> oder <c>PAUSED</c> oder null.</summary>
    public Run? GetActive() => QuerySingle($"SELECT {Columns} FROM runs WHERE status IN ('RUNNING', 'PAUSED');", Map);

    /// <summary>Der zuletzt begonnene Lauf oder null.</summary>
    public Run? GetLatest() => QuerySingle($"SELECT {Columns} FROM runs ORDER BY started_at DESC, id DESC LIMIT 1;", Map);

    /// <summary>Der zuletzt beendete Lauf mit <c>SUCCEEDED</c>, <c>PARTIAL</c> oder <c>NOTHING</c> oder null.</summary>
    public Run? GetLatestCompleted() => QuerySingle(
        $"SELECT {Columns} FROM runs WHERE status IN ('SUCCEEDED', 'PARTIAL', 'NOTHING') AND finished_at IS NOT NULL " +
        "ORDER BY finished_at DESC, id DESC LIMIT 1;", Map);

    /// <summary>Der jüngste Termin, für den ein Lauf angelegt wurde, oder null.</summary>
    public DateTimeOffset? GetLatestScheduledFor() =>
        Scalar("SELECT MAX(scheduled_for) FROM runs;") is string text ? DbValue.ToTime(text) : null;

    /// <summary>Die letzten <paramref name="limit"/> Läufe, neueste zuerst.</summary>
    public IReadOnlyList<Run> ListRecent(int limit) =>
        Query($"SELECT {Columns} FROM runs ORDER BY started_at DESC, id DESC LIMIT $limit;", Map, ("$limit", limit));

    /// <summary>Setzt den Zustand und gegebenenfalls das Ende.</summary>
    public bool SetStatus(long id, RunStatus status, DateTimeOffset? finishedAt = null) => Execute(
        "UPDATE runs SET status = $status, finished_at = $finished WHERE id = $id;",
        ("$status", status), ("$finished", finishedAt), ("$id", id)) == 1;

    /// <summary>Hält Claude-Version und -Profil fest.</summary>
    public bool SetClaudeInfo(long id, string? cliVersion, string? profile) => Execute(
        "UPDATE runs SET claude_cli_version = $version, claude_profile = $profile WHERE id = $id;",
        ("$version", cliVersion), ("$profile", profile), ("$id", id)) == 1;

    /// <summary>Ersetzt die JSON-Liste der Hinweise.</summary>
    public bool SetNotes(long id, string notes) =>
        Execute("UPDATE runs SET notes = $notes WHERE id = $id;", ("$notes", notes), ("$id", id)) == 1;

    private static Run Map(SqliteDataReader reader) => new()
    {
        Id = reader.Long("id"),
        Trigger = reader.Enum<RunTrigger>("trigger"),
        ScheduledFor = reader.TimeOrNull("scheduled_for"),
        CollectSince = reader.Time("collect_since"),
        Status = reader.Enum<RunStatus>("status"),
        StartedAt = reader.Time("started_at"),
        FinishedAt = reader.TimeOrNull("finished_at"),
        ClaudeCliVersion = reader.TextOrNull("claude_cli_version"),
        ClaudeProfile = reader.TextOrNull("claude_profile"),
        Notes = reader.Text("notes"),
    };
}
