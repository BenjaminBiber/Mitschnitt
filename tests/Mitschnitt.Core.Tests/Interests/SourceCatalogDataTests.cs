using Mitschnitt.Core.Interests;
using Mitschnitt.Core.Sources;
using Mitschnitt.Core.Storage.Repositories;

namespace Mitschnitt.Core.Tests.Interests;

public sealed class SourceCatalogDataTests
{
    [Fact]
    public void Eingebetteter_Katalog_laedt_und_deckt_jede_Kachel_aller_Bereiche_ab()
    {
        var catalog = SourceCatalogData.Default;

        Assert.True(catalog.Version >= 1);
        foreach (var area in TopicAreas.All)
        {
            Assert.Contains(catalog.Entries, e => e.Area == area.Key && e.IsGeneral);
            foreach (var tile in area.Tiles)
            {
                Assert.Contains(catalog.Entries, e => e.Area == area.Key && e.Tiles.Contains(tile.Name));
            }
        }
    }

    [Fact]
    public void Eintraege_sind_bereinigt_eindeutig_und_begruendet()
    {
        var catalog = SourceCatalogData.Default;

        Assert.All(catalog.Entries, e => Assert.Equal(e.Value, SourceValidator.NormalizeValue(e.Type, e.Value)));
        Assert.All(catalog.Entries, e => Assert.False(string.IsNullOrWhiteSpace(e.Reason)));
        foreach (var area in TopicAreas.All)
        {
            var keys = catalog.ForArea(area.Key).Select(e => SourceKey.Of(e.Type, e.Value)).ToList();
            Assert.Equal(keys.Count, keys.Distinct().Count());
        }
    }

    [Fact]
    public void Landwirtschaft_schlaegt_keine_US_Subreddits_vor()
    {
        var agrar = SourceCatalogData.Default.ForArea(TopicAreas.Agrar).ToList();

        Assert.DoesNotContain(agrar, e => e.Type == SourceType.Reddit && e.Value is "farming" or "agriculture");
    }

    [Theory]
    [InlineData("""{ "entries": [] }""", "version")]
    [InlineData("""{ "version": 1 }""", "entries")]
    [InlineData("""{ "version": 1, "entries": [ { "area": "sport", "type": "FEED", "value": "https://a.example/", "label": "A", "access": "free", "reason": "r" } ] }""", "unbekannter Bereich")]
    [InlineData("""{ "version": 1, "entries": [ { "area": "ki", "type": "RSS", "value": "https://a.example/", "label": "A", "access": "free", "reason": "r" } ] }""", "unbekannter Typ")]
    [InlineData("""{ "version": 1, "entries": [ { "area": "ki", "type": "FEED", "value": "kein link", "label": "A", "access": "free", "reason": "r" } ] }""", "http")]
    [InlineData("""{ "version": 1, "entries": [ { "area": "ki", "type": "FEED", "value": "https://a.example", "label": "A", "access": "free", "reason": "r" } ] }""", "bereinigten Form")]
    [InlineData("""{ "version": 1, "entries": [ { "area": "ki", "tiles": ["Landtechnik"], "type": "FEED", "value": "https://a.example/", "label": "A", "access": "free", "reason": "r" } ] }""", "Kachel „Landtechnik“")]
    [InlineData("""{ "version": 1, "entries": [ { "area": "ki", "type": "FEED", "value": "https://a.example/", "label": "A", "access": "teuer", "reason": "r" } ] }""", "access")]
    [InlineData("""{ "version": 1, "entries": [ { "area": "ki", "type": "FEED", "value": "https://a.example/", "label": "A", "access": "free" } ] }""", "reason")]
    [InlineData("""{ "version": 1, "entries": [ { "area": "ki", "type": "REDDIT", "value": "LocalLLaMA", "label": "A", "access": "free", "reason": "r" }, { "area": "ki", "type": "REDDIT", "value": "localllama", "label": "B", "access": "free", "reason": "r" } ] }""", "doppelt")]
    [InlineData("kein json", "kein gültiges JSON")]
    public void Kaputter_Katalog_scheitert_mit_klarer_Meldung(string json, string expected)
    {
        var error = Assert.Throws<InvalidDataException>(() => SourceCatalogData.Parse(json, requireAllTiles: false));

        Assert.Contains(expected, error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Kachel_ohne_Vorschlag_wird_gemeldet()
    {
        const string json = """{ "version": 1, "entries": [ { "area": "ki", "tiles": ["Neue Modelle"], "type": "HN_STORIES", "value": "100", "label": "HN", "access": "free", "reason": "r" } ] }""";

        var error = Assert.Throws<InvalidDataException>(() => SourceCatalogData.Parse(json));

        Assert.Contains("hat keinen Vorschlag", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Gleiche_Quelle_in_zwei_Bereichen_ist_erlaubt()
    {
        const string json = """{ "version": 2, "entries": [ { "area": "ki", "type": "HN_STORIES", "value": "100", "label": "HN", "access": "free", "reason": "r", "checked": true }, { "area": "tech", "tiles": ["Open Source"], "type": "HN_STORIES", "value": "100", "label": "HN", "access": "partial", "reason": "r" } ] }""";

        var catalog = SourceCatalogData.Parse(json, requireAllTiles: false);

        Assert.Equal(2, catalog.Version);
        Assert.Equal(2, catalog.Entries.Count);
        Assert.True(catalog.Entries[0].Checked);
        Assert.True(catalog.Entries[0].IsGeneral);
        Assert.Equal(SourceAccess.Partial, catalog.Entries[1].Access);
        Assert.Equal(["Open Source"], catalog.Entries[1].Tiles);
    }
}
