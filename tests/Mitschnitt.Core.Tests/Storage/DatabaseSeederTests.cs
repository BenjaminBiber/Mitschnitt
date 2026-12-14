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
                INSERT INTO interests (name, predefined, selected, weight, area) VALUES ('Neue Modelle', 1, 1, 1.4, 'ki');
                INSERT INTO interests (name, predefined, selected) VALUES ('Landtechnik', 0, 1);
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
        Assert.Contains(all, i => i is { Name: "Milchwirtschaft", Area: TopicAreas.Agrar, Predefined: true, Selected: false });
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
    public void Erster_Start_legt_Kacheln_Quellen_und_Aussprache_an()
    {
        Assert.True(new DatabaseSeeder(Database).Apply());

        var interests = new InterestRepository(Database).List();
        Assert.Equal(Tiles, interests.Count);
        Assert.Equal(16, interests.Count(i => i.Area == TopicAreas.Ki));
        Assert.All(interests, i => Assert.NotNull(TopicAreas.Find(i.Area)));
        Assert.All(interests, i => Assert.True(i.Predefined));
        Assert.All(interests, i => Assert.False(i.Selected));
        Assert.All(interests, i => Assert.Equal(1.0, i.Weight));

        var sources = new SourceRepository(Database).List();
        Assert.Equal(SeedData.Sources.Count, sources.Count);
        Assert.All(sources, s => Assert.True(s.Enabled));
        Assert.DoesNotContain(sources, s => s.Type == SourceType.YoutubeChannel);

        var terms = new PronunciationRepository(Database).List().Select(p => p.Term).ToList();
        Assert.Equal(["Anthropic", "Claude", "GitHub", "MCP"], terms.Where(t => t is "Anthropic" or "Claude" or "GitHub" or "MCP"));
    }

    [Fact]
    public void Quellen_entsprechen_der_Startliste_aus_R14()
    {
        new DatabaseSeeder(Database).Apply();
        var sources = new SourceRepository(Database).List();

        Assert.Equal(["ClaudeAI", "LocalLLaMA", "AI_Agents"], Values(sources, SourceType.Reddit));
        Assert.Equal(["100"], Values(sources, SourceType.HnStories));
        Assert.Equal(["30"], Values(sources, SourceType.HnShow));
        Assert.Equal(4, Values(sources, SourceType.Feed).Count);
        Assert.Equal(["https://www.anthropic.com/news"], Values(sources, SourceType.PageWatch));
        Assert.Equal(5, Values(sources, SourceType.GithubSearch).Count);
        Assert.Equal(["AnthropicAI", "claudeai", "OpenAI", "GoogleDeepMind", "simonw"], Values(sources, SourceType.XAccount));
        Assert.Single(Values(sources, SourceType.XSearch));
    }

    [Fact]
    public void Showcase_Quellen_sind_GitHub_Show_HN_und_X_Suche()
    {
        new DatabaseSeeder(Database).Apply();
        var showcase = new SourceRepository(Database).List().Where(s => s.IsShowcaseSource).Select(s => s.Type).Distinct().Order();

        Assert.Equal(new[] { SourceType.HnShow, SourceType.GithubSearch, SourceType.XSearch }.Order(), showcase);
    }

    [Fact]
    public void Zweiter_Start_aendert_nichts()
    {
        Assert.True(new DatabaseSeeder(Database).Apply());
        Assert.False(new DatabaseSeeder(Database).Apply());

        Assert.Equal(Tiles, new InterestRepository(Database).List().Count);
        Assert.Equal(SeedData.Sources.Count, new SourceRepository(Database).List().Count);
        Assert.Equal(SeedData.Pronunciations.Count, new PronunciationRepository(Database).List().Count);
    }

    [Fact]
    public void Loeschungen_und_Auswahl_des_Nutzers_bleiben_erhalten()
    {
        new DatabaseSeeder(Database).Apply();
        var interests = new InterestRepository(Database);
        var sources = new SourceRepository(Database);
        var pronunciations = new PronunciationRepository(Database);

        var first = interests.List()[0];
        interests.Update(first with { Selected = true, Weight = 1.5 });
        interests.Delete(interests.List()[1].Id);
        sources.Delete(sources.List()[0].Id);
        pronunciations.Delete(pronunciations.List()[0].Id);

        Assert.False(new DatabaseSeeder(Database).Apply());

        Assert.Equal(Tiles - 1, interests.List().Count);
        Assert.Equal(SeedData.Sources.Count - 1, sources.List().Count);
        Assert.Equal(SeedData.Pronunciations.Count - 1, pronunciations.List().Count);
        Assert.True(interests.Get(first.Id)!.Selected);
        Assert.Equal(1.5, interests.Get(first.Id)!.Weight);
    }

    [Fact]
    public void Vorhandene_Eintraege_blockieren_den_Start_nicht()
    {
        new SourceRepository(Database).Add(new Source { Type = SourceType.Reddit, Value = "ClaudeAI", Label = "Eigener Name", Enabled = false });
        new InterestRepository(Database).Add(new Interest { Name = "Neue Modelle", Selected = true });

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
        Assert.Equal(Tiles, SeedData.Interests.Select(i => i.Name).Distinct(StringComparer.OrdinalIgnoreCase).Count());
        Assert.Equal(SeedData.Sources.Count, SeedData.Sources.Select(s => (s.Type, s.Value)).Distinct().Count());
        Assert.Equal(SeedData.Pronunciations.Count, SeedData.Pronunciations.Select(p => p.Term).Distinct().Count());
    }

    private static List<string> Values(IEnumerable<Source> sources, SourceType type) =>
        sources.Where(s => s.Type == type).Select(s => s.Value).ToList();
}
