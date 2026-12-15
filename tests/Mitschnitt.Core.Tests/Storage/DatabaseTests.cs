using Microsoft.Data.Sqlite;
using Mitschnitt.Core.Storage;

namespace Mitschnitt.Core.Tests.Storage;

public sealed class DatabaseTests : IDisposable
{
    private readonly string _directory;
    private readonly Database _database;

    public DatabaseTests()
    {
        _directory = Path.Combine(Path.GetTempPath(), "mitschnitt-tests-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_directory);
        _database = new Database(Path.Combine(_directory, "mitschnitt.db"));
    }

    public void Dispose()
    {
        Directory.Delete(_directory, recursive: true);
    }

    [Fact]
    public void Initialize_spielt_alle_Migrationen_ein_und_ist_wiederholbar()
    {
        Assert.Equal(7, _database.Initialize());
        Assert.Equal(7, _database.Initialize());

        using var connection = _database.Open();
        Assert.Equal(6L, Scalar(connection, "SELECT count(*) FROM schema_version;"));
        Assert.Equal("channels", Scalar(connection, "SELECT name FROM schema_version WHERE version = 7;"));
        Assert.Equal("rating_reason", Scalar(connection, "SELECT name FROM schema_version WHERE version = 6;"));
        Assert.Equal("topic_background", Scalar(connection, "SELECT name FROM schema_version WHERE version = 5;"));
        Assert.Equal("source_blocks", Scalar(connection, "SELECT name FROM schema_version WHERE version = 4;"));
        Assert.Equal("interest_area", Scalar(connection, "SELECT name FROM schema_version WHERE version = 2;"));
        Assert.Equal("initial", Scalar(connection, "SELECT name FROM schema_version WHERE version = 1;"));
    }

    [Fact]
    public void Initialize_legt_alle_Tabellen_an()
    {
        _database.Initialize();

        using var connection = _database.Open();
        string[] expected =
        [
            "sources", "findings", "candidates", "tips", "interests", "ratings", "projects", "runs", "run_steps",
            "claude_calls", "usage_ledger", "episodes", "episode_topics", "pronunciations", "schema_version",
            "source_blocks", "channels", "source_channels", "channel_items", "item_ratings",
        ];
        foreach (var table in expected)
        {
            Assert.Equal(1L, Scalar(connection, $"SELECT count(*) FROM sqlite_master WHERE type = 'table' AND name = '{table}';"));
        }
    }

    [Fact]
    public void Verbindung_nutzt_WAL_und_Fremdschluessel()
    {
        _database.Initialize();

        using var connection = _database.Open();
        Assert.Equal("wal", Scalar(connection, "PRAGMA journal_mode;"));
        Assert.Equal(1L, Scalar(connection, "PRAGMA foreign_keys;"));
        AssertConstraint(connection, "INSERT INTO candidates (topic_key, run_id, kind, origin, status) VALUES ('k', 999, 'TOOL', 'AUTO', 'NEW');");
    }

    [Fact]
    public void Hoechstens_ein_Lauf_ist_RUNNING_oder_PAUSED()
    {
        _database.Initialize();

        using var connection = _database.Open();
        InsertRun(connection, "SUCCEEDED");
        InsertRun(connection, "FAILED");
        InsertRun(connection, "RUNNING");
        AssertConstraint(connection, RunSql("RUNNING"));
        AssertConstraint(connection, RunSql("PAUSED"));

        Execute(connection, "UPDATE runs SET status = 'PAUSED' WHERE status = 'RUNNING';");
        AssertConstraint(connection, RunSql("RUNNING"));

        Execute(connection, "UPDATE runs SET status = 'PARTIAL' WHERE status = 'PAUSED';");
        InsertRun(connection, "RUNNING");
    }

    [Fact]
    public void Eindeutige_Schluessel_greifen()
    {
        _database.Initialize();

        using var connection = _database.Open();
        Execute(connection, "INSERT INTO sources (id, type, value) VALUES (1, 'REDDIT', 'LocalLLaMA');");
        AssertConstraint(connection, "INSERT INTO sources (type, value) VALUES ('REDDIT', 'LocalLLaMA');");
        Execute(connection, "INSERT INTO sources (id, type, value) VALUES (2, 'FEED', 'LocalLLaMA');");

        Execute(connection, Finding(1, "a"));
        AssertConstraint(connection, Finding(1, "a"));
        Execute(connection, Finding(2, "a"));
        Execute(connection, Finding(null, "tip-1"));
        AssertConstraint(connection, Finding(null, "tip-1"));

        var runId = InsertRun(connection, "RUNNING");
        Execute(connection, $"INSERT INTO candidates (id, topic_key, run_id, kind, origin, status) VALUES (1, 'key', {runId}, 'TOOL', 'AUTO', 'NEW');");
        AssertConstraint(connection, $"INSERT INTO candidates (topic_key, run_id, kind, origin, status) VALUES ('key', {runId}, 'TOOL', 'AUTO', 'NEW');");

        Execute(connection, $"INSERT INTO run_steps (run_id, step, item_key, status) VALUES ({runId}, 'collect', 'source:1', 'DONE');");
        Execute(connection, $"INSERT INTO run_steps (run_id, step, item_key, status) VALUES ({runId}, 'collect', '', 'DONE');");
        AssertConstraint(connection, $"INSERT INTO run_steps (run_id, step, item_key, status) VALUES ({runId}, 'collect', 'source:1', 'PENDING');");

        Execute(connection, $"INSERT INTO episodes (id, run_id, kind, title, hook, script, created_at) VALUES (1, {runId}, 'FULL', 't', 'h', '{{}}', '2026-01-01T00:00:00Z');");
        Execute(connection, "INSERT INTO episode_topics (id, episode_id, position, title, summary, facts) VALUES (1, 1, 1, 't', 's', '[]');");
        Execute(connection, "INSERT INTO ratings (episode_topic_id, value, rated_at) VALUES (1, 'UP', '2026-01-01T00:00:00Z');");
        AssertConstraint(connection, "INSERT INTO ratings (episode_topic_id, value, rated_at) VALUES (1, 'DOWN', '2026-01-01T00:00:00Z');");

        Execute(connection, "INSERT INTO channels (id, name, position, created_at) VALUES (1, 'KI', 1, '2026-01-01T00:00:00Z'), (2, 'Tech', 2, '2026-01-01T00:00:00Z');");
        AssertConstraint(connection, "INSERT INTO channels (name, position, created_at) VALUES ('ki', 3, '2026-01-01T00:00:00Z');");
        Execute(connection, "INSERT INTO interests (channel_id, name) VALUES (1, 'Agents');");
        AssertConstraint(connection, "INSERT INTO interests (channel_id, name) VALUES (1, 'Agents');");
        Execute(connection, "INSERT INTO interests (channel_id, name) VALUES (2, 'Agents');");
        Execute(connection, "INSERT INTO projects (name, path) VALUES ('p', 'C:\\p');");
        AssertConstraint(connection, "INSERT INTO projects (name, path) VALUES ('q', 'C:\\p');");
        Execute(connection, "INSERT INTO pronunciations (term, spoken) VALUES ('GPT', 'G P T');");
        Execute(connection, "INSERT INTO pronunciations (term, spoken) VALUES ('gpt', 'g p t');");
        AssertConstraint(connection, "INSERT INTO pronunciations (term, spoken) VALUES ('GPT', 'x');");
    }

    [Fact]
    public void Migrationsname_wird_geprueft()
    {
        var migration = Migration.Parse("0012_add_index", "SELECT 1;");
        Assert.Equal(12, migration.Version);
        Assert.Equal("add_index", migration.Name);
        Assert.Throws<FormatException>(() => Migration.Parse("initial", ""));
        Assert.Throws<FormatException>(() => Migration.Parse("0000_null", ""));
    }

    [Fact]
    public void Fehlerhafte_Migration_wird_zurueckgerollt()
    {
        using var connection = _database.Open();
        var runner = new MigrationRunner(
        [
            new Migration(1, "ok", "CREATE TABLE a (id INTEGER PRIMARY KEY);"),
            new Migration(2, "kaputt", "CREATE TABLE b (id INTEGER PRIMARY KEY); SELECT * FROM fehlt;"),
        ]);

        Assert.Throws<SqliteException>(() => runner.Migrate(connection));
        Assert.Equal(1, MigrationRunner.CurrentVersion(connection));
        Assert.Equal(0L, Scalar(connection, "SELECT count(*) FROM sqlite_master WHERE name = 'b';"));
    }

    private static string Finding(int? sourceId, string externalId) =>
        $"INSERT INTO findings (source_id, external_id, url, title, text, fetch_path, first_seen_at) VALUES ({(sourceId?.ToString() ?? "NULL")}, '{externalId}', 'https://x', 't', '', 'DIRECT', '2026-01-01T00:00:00Z');";

    private static string RunSql(string status) =>
        $"INSERT INTO runs (trigger, collect_since, status, started_at) VALUES ('MANUAL', '2026-01-01T00:00:00Z', '{status}', '2026-01-01T00:00:00Z'); SELECT last_insert_rowid();";

    private static long InsertRun(SqliteConnection connection, string status) => (long)Scalar(connection, RunSql(status))!;

    private static void AssertConstraint(SqliteConnection connection, string sql)
    {
        var exception = Assert.Throws<SqliteException>(() => Execute(connection, sql));
        Assert.Equal(19, exception.SqliteErrorCode);
    }

    private static void Execute(SqliteConnection connection, string sql)
    {
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        command.ExecuteNonQuery();
    }

    private static object? Scalar(SqliteConnection connection, string sql)
    {
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        return command.ExecuteScalar();
    }
}
