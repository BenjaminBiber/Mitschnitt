using Microsoft.Data.Sqlite;

namespace Mitschnitt.Core.Storage.Repositories;

/// <summary>Zugriff auf <c>claude_calls</c>.</summary>
public sealed class ClaudeCallRepository(Database database) : RepositoryBase(database)
{
    private const string Columns =
        "id, run_id, step, item_key, model, input_tokens, output_tokens, cache_read_tokens, cache_creation_tokens, " +
        "web_searches, web_fetches, reported_cost_usd, duration_ms, num_turns, outcome, at";

    /// <summary>Hält einen Aufruf fest und gibt die ID zurück.</summary>
    public long Add(ClaudeCallRecord call) => Insert(
        "INSERT INTO claude_calls (run_id, step, item_key, model, input_tokens, output_tokens, cache_read_tokens, cache_creation_tokens, " +
        "web_searches, web_fetches, reported_cost_usd, duration_ms, num_turns, outcome, at) " +
        "VALUES ($run, $step, $item, $model, $in, $out, $cacheRead, $cacheCreation, $searches, $fetches, $cost, $duration, $turns, $outcome, $at) RETURNING id;",
        ("$run", call.RunId), ("$step", call.Step), ("$item", call.ItemKey), ("$model", call.Model), ("$in", call.InputTokens),
        ("$out", call.OutputTokens), ("$cacheRead", call.CacheReadTokens), ("$cacheCreation", call.CacheCreationTokens),
        ("$searches", call.WebSearches), ("$fetches", call.WebFetches), ("$cost", call.ReportedCostUsd), ("$duration", call.DurationMs),
        ("$turns", call.NumTurns), ("$outcome", call.Outcome), ("$at", call.At));

    /// <summary>Aufrufe eines Laufs in zeitlicher Reihenfolge.</summary>
    public IReadOnlyList<ClaudeCallRecord> ListByRun(long runId) =>
        Query($"SELECT {Columns} FROM claude_calls WHERE run_id = $run ORDER BY at, id;", Map, ("$run", runId));

    /// <summary>Aufrufe im Zeitraum [<paramref name="from"/>, <paramref name="to"/>).</summary>
    public IReadOnlyList<ClaudeCallRecord> ListBetween(DateTimeOffset from, DateTimeOffset to) =>
        Query($"SELECT {Columns} FROM claude_calls WHERE at >= $from AND at < $to ORDER BY at, id;", Map, ("$from", from), ("$to", to));

    private static ClaudeCallRecord Map(SqliteDataReader reader) => new()
    {
        Id = reader.Long("id"),
        RunId = reader.LongOrNull("run_id"),
        Step = reader.Text("step"),
        ItemKey = reader.Text("item_key"),
        Model = reader.Text("model"),
        InputTokens = reader.Long("input_tokens"),
        OutputTokens = reader.Long("output_tokens"),
        CacheReadTokens = reader.Long("cache_read_tokens"),
        CacheCreationTokens = reader.Long("cache_creation_tokens"),
        WebSearches = reader.Int("web_searches"),
        WebFetches = reader.Int("web_fetches"),
        ReportedCostUsd = reader.DoubleOrNull("reported_cost_usd"),
        DurationMs = reader.Long("duration_ms"),
        NumTurns = reader.Int("num_turns"),
        Outcome = reader.Enum<ClaudeCallOutcome>("outcome"),
        At = reader.Time("at"),
    };
}
