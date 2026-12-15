using Mitschnitt.Core.Interests;
using Mitschnitt.Core.Storage.Repositories;
using Mitschnitt.Core.Storage.Seed;

namespace Mitschnitt.Core.Tests.Storage;

public sealed class DatabaseSeederTests : TempDatabase
{
    private static readonly int Tiles = TopicAreas.All.Sum(a => a.Tiles.Count);

    [Fact]
    public void Bestehende_Installation_bekommt_die_Kacheln_neuer_Bereiche_genau_einmal()
    {
        // Stand vor den Themenbereichen: nur die KI-Kacheln, Startwerte vermerkt.
        using (var connection = Database.Open())
        {
            using var command = connection.CreateCommand();
            command.CommandText = """
                CREATE TABLE seed_state (name TEXT PRIMARY KEY, applied_at TEXT NOT NULL);
                INSERT INTO seed_state (name, applied_at) VALUES ('start-values', '2026-01-01T00:00:00Z');
                INSERT INTO channels (id, name, template_key, active, position, created_at) VALUES (1, 'KI', 'ki', 1, 1, '2026-01-01T00:00:00Z'), (2, 'Weitere Themen', NULL, 1, 4, '2026-01-01T00:00:00Z');
                INSERT INTO interests (channel_id, name, predefined, selected, weight) VALUES (1, 'Neue Modelle', 1, 1, 1.4);
                INSERT INTO interests (channel_id, name, predefined, selected) VALUES (2, 'Landtechnik', 0, 1);
                """;
            command.ExecuteNonQuery();
        }

        Assert.False(new DatabaseSeeder(Database).Apply());

        var interests = new InterestRepository(Database);
        var all = interests.List();
        Assert.Equal(Tiles, all.Count);
        var kept = all.Single(i => i.Name == "Neue Modelle");
        Assert.True(kept.Selected);
        Assert.Equal(1.4, kept.Weight);
        Assert.False(all.Single(i => i.Name == "Landtechnik").Predefined);
        var channels = new ChannelRepository(Database).List();
        Assert.Equal([("KI", true), ("Weitere Themen", true), ("Tech", false), ("Landwirtschaft", false)], channels.Select(c => (c.Name, c.Active)));
        var farm = channels.Single(c => c.TemplateKey == TopicAreas.Agrar).Id;
        Assert.Contains(all, i => i is { Name: "Milchwirtschaft", Predefined: true, Selected: false } && i.ChannelId == farm);
        Assert.Empty(new SourceRepository(Database).List());

        interests.Delete(all.Single(i => i.Name == "Milchwirtschaft").Id);
        Assert.False(new DatabaseSeeder(Database).Apply());
        Assert.Equal(Tiles - 1, interests.List().Count);
    }

    [Fact]
    public void Bestehende_Installation_bekommt_spaetere_Aussprache_genau_einmal()
    {
        // Stand vor Qwen: Startwerte und Kacheln vermerkt, „Claude“ hat der Nutzer gelöscht.
        using (var connection = Database.Open())
        {
            using var command = connection.CreateCommand();
            command.CommandText = """
                CREATE TABLE seed_state (name TEXT PRIMARY KEY, applied_at TEXT NOT NULL);
                INSERT INTO seed_state (name, applied_at) VALUES ('start-values', '2026-01-01T00:00:00Z'), ('area-tiles', '2026-01-01T00:00:00Z');
                INSERT INTO pronunciations (term, spoken, enabled) VALUES ('GitHub', 'Gitthab', 1);
                """;
            command.ExecuteNonQuery();
        }

        var pronunciations = new PronunciationRepository(Database);
        Assert.False(new DatabaseSeeder(Database).Apply());
        Assert.Equal(["GitHub", "Qwen"], pronunciations.List().Select(p => p.Term).Order());
        Assert.Equal("Kwenn", pronunciations.List().Single(p => p.Term == "Qwen").Spoken);

        pronunciations.Delete(pronunciations.List().Single(p => p.Term == "Qwen").Id);
        Assert.False(new DatabaseSeeder(Database).Apply());
        Assert.Equal(["GitHub"], pronunciations.List().Select(p => p.Term));
    }

    [Fact]
    public void Spaetere_Aussprache_ueberschreibt_keinen_eigenen_Eintrag()
    {
        using (var connection = Database.Open())
        {
            using var command = connection.CreateCommand();
            command.CommandText = """
                CREATE TABLE seed_state (name TEXT PRIMARY KEY, applied_at TEXT NOT NULL);
                INSERT INTO seed_state (name, applied_at) VALUES ('start-values', '2026-01-01T00:00:00Z'), ('area-tiles', '2026-01-01T00:00:00Z');
                INSERT INTO pronunciations (term, spoken, enabled) VALUES ('Qwen', 'Tschwen', 0);
                """;
            command.ExecuteNonQuery();
        }

        Assert.False(new DatabaseSeeder(Database).Apply());
        var qwen = new PronunciationRepository(Database).List().Single(p => p.Term == "Qwen");
        Assert.Equal("Tschwen", qwen.Spoken);
        Assert.False(qwen.Enabled);
    }

    [Fact]
    public void Erster_Start_legt_Kacheln_und_Aussprache_aber_keine_Quellen_an()
    {
        Assert.True(new DatabaseSeeder(Database).Apply());

        var interests = new InterestRepository(Database).List();
        Assert.Equal(Tiles, interests.Count);
        var channels = new ChannelRepository(Database).List();
        Assert.Equal(TopicAreas.All.Select(a => (a.Key, a.Name, a.Audience)), channels.Select(c => (c.TemplateKey!, c.Name, c.Perspective!)));
        Assert.All(channels, c => Assert.False(c.Active));
        Assert.Equal(16, interests.Count(i => i.ChannelId == channels[0].Id));
        Assert.All(interests, i => Assert.True(i.Predefined));
        Assert.All(interests, i => Assert.False(i.Selected));
        Assert.All(interests, i => Assert.Equal(1.0, i.Weight));

        // Keine festen Startquellen mehr (Issue #3): kein Hacker News, Reddit, GitHub oder X ohne Auswahl des Nutzers.
        Assert.Empty(new SourceRepository(Database).List());

        var terms = new PronunciationRepository(Database).List().Select(p => p.Term).ToList();
        Assert.Equal(["Anthropic", "Claude", "GitHub", "MCP"], terms.Where(t => t is "Anthropic" or "Claude" or "GitHub" or "MCP"));
    }

    [Fact]
    public void Bestehende_Installation_behaelt_ihre_Quellen_unveraendert()
    {
        // Stand vor Issue #3: Startwerte vermerkt, Quellen aus dem früheren KI-Paket, eine davon vom Nutzer geändert.
        using (var connection = Database.Open())
        {
            using var command = connection.CreateCommand();
            command.CommandText = """
                CREATE TABLE seed_state (name TEXT PRIMARY KEY, applied_at TEXT NOT NULL);
                INSERT INTO seed_state (name, applied_at) VALUES ('start-values', '2026-01-01T00:00:00Z'), ('area-tiles', '2026-01-01T00:00:00Z'), ('later-pronunciations-1', '2026-01-01T00:00:00Z');
                INSERT INTO sources (type, value, label, is_showcase_source, enabled) VALUES ('HN_STORIES', '100', 'Hacker News', 0, 1);
                INSERT INTO sources (type, value, label, is_showcase_source, enabled) VALUES ('REDDIT', 'ClaudeAI', 'Mein Reddit', 0, 0);
                """;
            command.ExecuteNonQuery();
        }

        var before = new SourceRepository(Database).List();
        Assert.False(new DatabaseSeeder(Database).Apply());

        Assert.Equal(before, new SourceRepository(Database).List());
    }

    [Fact]
    public void Zweiter_Start_aendert_nichts()
    {
        Assert.True(new DatabaseSeeder(Database).Apply());
        Assert.False(new DatabaseSeeder(Database).Apply());

        Assert.Equal(Tiles, new InterestRepository(Database).List().Count);
        Assert.Empty(new SourceRepository(Database).List());
        Assert.Equal(SeedData.Pronunciations.Count, new PronunciationRepository(Database).List().Count);
    }

    [Fact]
    public void Loeschungen_und_Auswahl_des_Nutzers_bleiben_erhalten()
    {
        new DatabaseSeeder(Database).Apply();
        var interests = new InterestRepository(Database);
        var pronunciations = new PronunciationRepository(Database);

        var first = interests.List()[0];
        interests.Update(first with { Selected = true, Weight = 1.5 });
        interests.Delete(interests.List()[1].Id);
        pronunciations.Delete(pronunciations.List()[0].Id);

        Assert.False(new DatabaseSeeder(Database).Apply());

        Assert.Equal(Tiles - 1, interests.List().Count);
        Assert.Equal(SeedData.Pronunciations.Count - 1, pronunciations.List().Count);
        Assert.True(interests.Get(first.Id)!.Selected);
        Assert.Equal(1.5, interests.Get(first.Id)!.Weight);
    }

    [Fact]
    public void Vorhandene_Eintraege_blockieren_den_Start_nicht()
    {
        new SourceRepository(Database).Add(new Source { Type = SourceType.Reddit, Value = "ClaudeAI", Label = "Eigener Name", Enabled = false });
        new InterestRepository(Database).Add(new Interest { ChannelId = Database.AddChannel("Eigener"), Name = "Neue Modelle", Selected = true });

        Assert.True(new DatabaseSeeder(Database).Apply());

        var reddit = new SourceRepository(Database).List().Single(s => s is { Type: SourceType.Reddit, Value: "ClaudeAI" });
        Assert.Equal("Eigener Name", reddit.Label);
        Assert.False(reddit.Enabled);
        var interest = new InterestRepository(Database).List().Single(i => i.Name == "Neue Modelle");
        Assert.True(interest.Selected);
        Assert.False(interest.Predefined);
        Assert.Equal(Tiles, new InterestRepository(Database).List().Count);
    }

    [Fact]
    public void Startwerte_sind_in_sich_eindeutig()
    {
        Assert.Equal(Tiles, TopicAreas.All.SelectMany(a => a.Tiles).Select(t => t.Name).Distinct(StringComparer.OrdinalIgnoreCase).Count());
        Assert.Equal(SeedData.Pronunciations.Count, SeedData.Pronunciations.Select(p => p.Term).Distinct().Count());
    }
}
