using Microsoft.Data.Sqlite;
using Mitschnitt.Core.Channels;
using Mitschnitt.Core.Settings;
using Mitschnitt.Core.Storage;
using Mitschnitt.Core.Storage.Repositories;
using Mitschnitt.Core.Storage.Seed;

namespace Mitschnitt.Core.Tests.Storage;

/// <summary>Übernahme eines Datenbestands der Version vor den Themenkanälen (Schema 6), FR-005 und SC-008 der 002-Spec.</summary>
public sealed class ChannelMigrationTests : IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), "mitschnitt-tests-" + Guid.NewGuid().ToString("N"));
    private readonly Database _database;

    public ChannelMigrationTests()
    {
        Directory.CreateDirectory(_directory);
        _database = new Database(Path.Combine(_directory, "mitschnitt.db"));
    }

    public void Dispose() => Directory.Delete(_directory, recursive: true);

    private void CreateOldInstallation(string data)
    {
        using var connection = _database.Open();
        new MigrationRunner(new MigrationRunner().Migrations.Where(m => m.Version <= 6)).Migrate(connection);
        using var command = connection.CreateCommand();
        command.CommandText = """
            CREATE TABLE seed_state (name TEXT PRIMARY KEY, applied_at TEXT NOT NULL);
            INSERT INTO seed_state (name, applied_at) VALUES
              ('start-values', '2026-01-01T00:00:00Z'), ('area-tiles', '2026-01-01T00:00:00Z'), ('later-pronunciations-1', '2026-01-01T00:00:00Z');
            """ + data;
        command.ExecuteNonQuery();
    }

    private const string Data = """
        INSERT INTO interests (id, name, description, predefined, selected, weight, area) VALUES
          (5, 'Neue Modelle', 'd', 1, 1, 1.4, 'ki'), (6, 'MCP-Server', 'd', 1, 0, 1.0, 'ki'), (7, 'Gadgets', 'd', 1, 0, 0.8, 'tech'),
          (9, 'Landtechnik', 'd', 1, 1, 1.2, 'agrar'), (12, 'Barrierefreiheit', 'eigen', 0, 1, 1.7, NULL);
        INSERT INTO sources (id, type, value, label, enabled, last_fetched_at, last_error) VALUES
          (1, 'FEED', 'https://a.example/feed', 'A', 1, '2026-02-28T06:00:00.000Z', NULL),
          (2, 'FEED', 'https://b.example/feed', 'B', 1, '2026-02-28T06:00:00.000Z', 'HTTP 500');
        INSERT INTO runs (id, trigger, collect_since, status, started_at, finished_at) VALUES
          (1, 'SCHEDULED', '2026-02-20T00:00:00.000Z', 'SUCCEEDED', '2026-02-28T06:00:00.000Z', '2026-02-28T06:30:00.000Z');
        INSERT INTO candidates (id, topic_key, run_id, kind, origin, score, interest_ids, status, reject_reason) VALUES
          (1, 'k1', 1, 'TOOL', 'AUTO', 82, '[5,9]', 'COVERED', NULL),
          (2, 'k2', 1, 'TOOL', 'AUTO', 71, '[12]', 'SCORED', NULL),
          (3, 'k3', 1, 'TOOL', 'AUTO', 64, '[]', 'SCORED', NULL),
          (4, 'k4', 1, 'TOOL', 'AUTO', NULL, '[]', 'REJECTED', 'Dublette von 2');
        INSERT INTO findings (id, source_id, external_id, url, title, text, fetch_path, first_seen_at, candidate_id) VALUES
          (1, 1, 'e1', 'https://a.example/1', 'Eins', 'T', 'DIRECT', '2026-02-28T06:00:00.000Z', 1),
          (2, 1, 'e2', 'https://a.example/2', 'Zwei', 'T', 'DIRECT', '2026-02-28T06:00:00.000Z', 2);
        INSERT INTO episodes (id, run_id, kind, title, hook, script, created_at) VALUES (1, 1, 'FULL', 'Folge 1', 'H', '{"a":1}', '2026-02-28T06:30:00.000Z');
        INSERT INTO episode_topics (id, episode_id, candidate_id, position, is_main, title, summary, facts) VALUES (1, 1, 1, 1, 1, 'Eins', 'S', '[]');
        INSERT INTO ratings (id, episode_topic_id, value, rated_at, applied_delta, reason) VALUES (1, 1, 'UP', '2026-03-01T00:00:00.000Z', '{"5":0.1}', 'gut');
        """;

    [Fact]
    public void Bereiche_Kacheln_und_Gewichte_werden_zu_Kanaelen_und_Stichworten()
    {
        CreateOldInstallation(Data);

        Assert.Equal(7, _database.Initialize());
        Assert.False(new DatabaseSeeder(_database).Apply());

        var channels = new ChannelRepository(_database).List();
        Assert.Equal(
            [("KI", "ki", true), ("Tech", "tech", false), ("Landwirtschaft", "agrar", true), ("Weitere Themen", null, true)],
            channels.Select(c => (c.Name, c.TemplateKey, c.Active)));
        Assert.Equal(Core.Interests.TopicAreas.All.Select(a => a.Audience), channels.Take(3).Select(c => c.Perspective!));
        var interests = new InterestRepository(_database).List().ToDictionary(i => i.Id);
        Assert.Equal([5L, 6, 7, 9, 12], interests.Keys.Order());
        Assert.Equal((channels[0].Id, true, 1.4), (interests[5].ChannelId, interests[5].Selected, interests[5].Weight));
        Assert.Equal((channels[1].Id, false, 0.8), (interests[7].ChannelId, interests[7].Selected, interests[7].Weight));
        Assert.Equal((channels[3].Id, true, 1.7, "eigen"), (interests[12].ChannelId, interests[12].Selected, interests[12].Weight, interests[12].Description));
        Assert.Empty(new SourceChannelRepository(_database).BySource());
    }

    [Fact]
    public void Kandidaten_Bewertungen_Folgen_und_Quellen_bleiben_erhalten()
    {
        CreateOldInstallation(Data);
        _database.Initialize();

        var channels = new ChannelRepository(_database).List();
        var candidates = new CandidateRepository(_database);
        var items = new ChannelItemRepository(_database);
        Assert.Equal(CandidateStatus.Covered, candidates.Get(1)!.Status);
        Assert.Equal([(channels[0].Id, 82, 5L), (channels[2].Id, 82, 9L)],
            items.ListByCandidate(1).OrderBy(i => i.ChannelId).Select(i => (i.ChannelId, i.Score, i.InterestIds.Single())));
        Assert.Equal(CandidateStatus.Scored, candidates.Get(2)!.Status);
        Assert.Equal(channels[3].Id, Assert.Single(items.ListByCandidate(2)).ChannelId);
        Assert.Equal(channels.Select(c => c.Id), candidates.Get(2)!.ScoredChannelIds.Order());

        // Bewertet, aber ohne Thema: wird beim nächsten Lauf je Kanal eingeordnet.
        Assert.Equal(CandidateStatus.New, candidates.Get(3)!.Status);
        Assert.Equal(64, candidates.Get(3)!.Score);
        Assert.Equal(CandidateStatus.Rejected, candidates.Get(4)!.Status);

        Assert.Equal("Folge 1", new EpisodeRepository(_database).Get(1)!.Title);
        Assert.Equal(1, Assert.Single(new EpisodeTopicRepository(_database).ListByEpisode(1)).CandidateId);
        Assert.Equal(RunKind.Podcast, new RunRepository(_database).Get(1)!.Kind);
        var rated = Assert.Single(new RatingRepository(_database).ListRecentForChannel(channels[0].Id, 10));
        Assert.Equal(("Eins", "gut"), (rated.Title, rated.Reason));
        Assert.Empty(new RatingRepository(_database).ListRecentForChannel(channels[1].Id, 10));

        var sources = new SourceRepository(_database).List().ToDictionary(s => s.Id);
        Assert.NotNull(sources[1].LastSuccessAt);
        Assert.Null(sources[2].LastSuccessAt);
        using var connection = _database.Open();
        using var check = connection.CreateCommand();
        check.CommandText = "SELECT count(*) FROM pragma_foreign_key_check;";
        Assert.Equal(0L, check.ExecuteScalar());
    }

    [Fact]
    public void Wichtigkeit_aus_den_Einstellungen_kommt_nach_der_Migration_in_die_Kanaele()
    {
        CreateOldInstallation(Data);
        var path = Path.Combine(_directory, "settings.json");
        File.WriteAllText(path, """{ "maxTopics": 4, "areaPriorities": { "agrar": "high", "tech": "low" } }""");
        _database.Initialize();

        Assert.True(new ChannelPriorityImport(_database, new SettingsStore(path)).Apply());

        Assert.Equal([ChannelPriority.Normal, ChannelPriority.Low, ChannelPriority.High, ChannelPriority.Normal],
            new ChannelRepository(_database).List().Select(c => c.Priority));
    }

    [Fact]
    public void Ohne_eigene_Themen_entsteht_kein_Sammelkanal()
    {
        CreateOldInstallation("INSERT INTO interests (name, predefined, selected, area) VALUES ('Neue Modelle', 1, 1, 'ki');");
        _database.Initialize();

        Assert.Equal(["KI", "Tech", "Landwirtschaft"], new ChannelRepository(_database).List().Select(c => c.Name));
    }

    [Fact]
    public void Neue_Installation_hat_nach_der_Migration_noch_keine_Kanaele()
    {
        _database.Initialize();

        Assert.Empty(new ChannelRepository(_database).List());
    }
}
