using Microsoft.Data.Sqlite;

namespace Mitschnitt.Core.Storage.Repositories;

/// <summary>Zugriff auf <c>run_steps</c>.</summary>
public sealed class RunStepRepository(Database database) : RepositoryBase(database)
{
    private const string Columns = "id, run_id, step, item_key, status, output, error, attempts, started_at, finished_at";

    /// <summary>Liest den Checkpoint zu (Lauf, Schritt, Teil) oder null.</summary>
    public RunStep? Get(long runId, string step, string itemKey = "") => QuerySingle(
        $"SELECT {Columns} FROM run_steps WHERE run_id = $run AND step = $step AND item_key = $item;",
        Map, ("$run", runId), ("$step", step), ("$item", itemKey));

    /// <summary>Alle Checkpoints eines Laufs in Anlagereihenfolge.</summary>
    public IReadOnlyList<RunStep> ListByRun(long runId) =>
        Query($"SELECT {Columns} FROM run_steps WHERE run_id = $run ORDER BY id;", Map, ("$run", runId));

    /// <summary>Markiert einen Checkpoint als laufend, legt ihn bei Bedarf an und zählt den Versuch.</summary>
    /// <returns>ID des Checkpoints.</returns>
    public long Start(long runId, string step, string itemKey, DateTimeOffset startedAt) => Insert(
        "INSERT INTO run_steps (run_id, step, item_key, status, attempts, started_at) VALUES ($run, $step, $item, 'RUNNING', 1, $started) " +
        "ON CONFLICT (run_id, step, item_key) DO UPDATE SET status = 'RUNNING', attempts = attempts + 1, error = NULL, " +
        "started_at = excluded.started_at, finished_at = NULL RETURNING id;",
        ("$run", runId), ("$step", step), ("$item", itemKey), ("$started", startedAt));

    /// <summary>Schließt einen Checkpoint mit Zustand, Ergebnis und Fehler ab.</summary>
    public bool Finish(long id, RunStepStatus status, string? output, string? error, DateTimeOffset? finishedAt) => Execute(
        "UPDATE run_steps SET status = $status, output = $output, error = $error, finished_at = $finished WHERE id = $id;",
        ("$status", status), ("$output", output), ("$error", error), ("$finished", finishedAt), ("$id", id)) == 1;

    /// <summary>Setzt alle laufenden Checkpoints eines Laufs auf <see cref="RunStepStatus.Paused"/>.</summary>
    /// <returns>Zahl der angehaltenen Checkpoints.</returns>
    public int PauseRunning(long runId) =>
        Execute("UPDATE run_steps SET status = 'PAUSED' WHERE run_id = $run AND status = 'RUNNING';", ("$run", runId));

    /// <summary>Schließt alle laufenden Checkpoints eines Laufs mit Fehler ab, wenn er statt zu pausieren endet.</summary>
    public int FailRunning(long runId, string error, DateTimeOffset finishedAt) => Execute(
        "UPDATE run_steps SET status = 'FAILED', error = $error, finished_at = $at WHERE run_id = $run AND status = 'RUNNING';",
        ("$error", error), ("$at", finishedAt), ("$run", runId));

    /// <summary>Wann zuletzt ein Lauf gesammelt und zusammengeführt hat, oder null.</summary>
    public DateTimeOffset? LastMergedAt() =>
        Scalar("SELECT MAX(finished_at) FROM run_steps WHERE step = 'MERGE' AND item_key = '' AND status = 'DONE';") is string text
            ? DbValue.ToTime(text)
            : null;

    private static RunStep Map(SqliteDataReader reader) => new()
    {
        Id = reader.Long("id"),
        RunId = reader.Long("run_id"),
        Step = reader.Text("step"),
        ItemKey = reader.Text("item_key"),
        Status = reader.Enum<RunStepStatus>("status"),
        Output = reader.TextOrNull("output"),
        Error = reader.TextOrNull("error"),
        Attempts = reader.Int("attempts"),
        StartedAt = reader.TimeOrNull("started_at"),
        FinishedAt = reader.TimeOrNull("finished_at"),
    };
}
