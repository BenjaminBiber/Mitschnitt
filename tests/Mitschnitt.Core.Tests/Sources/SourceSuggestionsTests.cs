using Mitschnitt.Core.Interests;
using Mitschnitt.Core.Sources;
using Mitschnitt.Core.Storage.Repositories;
using Mitschnitt.Core.Tests.Storage;

namespace Mitschnitt.Core.Tests.Sources;

public sealed class SourceSuggestionsTests : TempDatabase
{
    private const string Json = """
        { "version": 1, "entries": [
          { "area": "ki", "type": "HN_STORIES", "value": "100", "label": "HN", "access": "free", "reason": "allgemein", "checked": true },
          { "area": "ki", "tiles": ["Lokale Modelle"], "type": "REDDIT", "value": "LocalLLaMA", "label": "r/LocalLLaMA", "access": "free", "reason": "lokal", "checked": true },
          { "area": "ki", "tiles": ["Neue Modelle"], "type": "FEED", "value": "https://paid.example/feed", "label": "Bezahlt", "access": "paid", "reason": "teuer" },
          { "area": "ki", "tiles": ["Neue Modelle"], "type": "FEED", "value": "https://free.example/feed", "label": "Frei", "access": "free", "reason": "frei", "showcase": true },
          { "area": "tech", "type": "HN_STORIES", "value": "100", "label": "HN", "access": "free", "reason": "allgemein" },
          { "area": "tech", "tiles": ["Open Source"], "type": "REDDIT", "value": "opensource", "label": "r/opensource", "access": "free", "reason": "os" },
          { "area": "agrar", "tiles": ["Landtechnik"], "type": "PAGE_WATCH", "value": "https://www.profi.de/", "label": "profi", "access": "partial", "reason": "technik" }
        ] }
        """;

    private static readonly SourceCatalogData Catalog = SourceCatalogData.Parse(Json, requireAllTiles: false);

    private static Interest Tile(string name, string area, bool selected = true) =>
        new() { Name = name, Area = area, Predefined = true, Selected = selected };

    [Fact]
    public void Ohne_gewaehlte_Themen_gibt_es_keine_Vorschlaege()
    {
        Assert.Empty(SourceSuggestions.Select(Catalog, [Tile("Neue Modelle", "ki", selected: false)], []));
    }

    [Fact]
    public void Gewaehlte_Kacheln_und_allgemeine_Quellen_ihres_Bereichs_Kachel_Treffer_zuerst_frei_vor_bezahlt()
    {
        var list = SourceSuggestions.Select(Catalog, [Tile("Neue Modelle", "ki"), Tile("Landtechnik", "agrar", selected: false)], []);

        Assert.Equal(["Frei", "Bezahlt", "HN"], list.Select(s => s.Label));
        Assert.Equal(["Neue Modelle"], list[0].Tiles);
        Assert.Empty(list[2].Tiles);
        Assert.Equal("paid", list[1].Access);
        Assert.True(list[0].IsShowcaseSource);
        Assert.False(list[0].Checked);
        Assert.True(list[2].Checked);
        Assert.Equal("FEED", list[0].Type);
    }

    [Fact]
    public void Eigenes_Thema_mit_Bereich_bringt_nur_die_allgemeinen_Quellen()
    {
        var own = new Interest { Name = "Agrar-Drohnen", Area = "tech", Predefined = false, Selected = true };

        var list = SourceSuggestions.Select(Catalog, [own], []);

        Assert.Equal(["HN"], list.Select(s => s.Label));
        Assert.Equal("tech", list[0].Area);
    }

    [Fact]
    public void Dieselbe_Quelle_aus_zwei_Bereichen_erscheint_einmal()
    {
        var list = SourceSuggestions.Select(Catalog, [Tile("Lokale Modelle", "ki"), Tile("Open Source", "tech")], []);

        Assert.Single(list, s => s.Type == "HN_STORIES");
        Assert.Equal(["r/LocalLLaMA", "r/opensource", "HN"], list.Select(s => s.Label));
    }

    [Fact]
    public void Vorhandene_Quellen_sind_markiert_auch_in_anderer_Schreibweise()
    {
        Source[] existing = [new() { Type = SourceType.Reddit, Value = "localllama" }];

        var list = SourceSuggestions.Select(Catalog, [Tile("Lokale Modelle", "ki")], existing);

        Assert.True(list.Single(s => s.Label == "r/LocalLLaMA").Exists);
        Assert.False(list.Single(s => s.Label == "HN").Exists);
    }

    [Fact]
    public void Filter_entfernt_gesperrte_Quellen_vor_dem_Anzeigen()
    {
        var list = SourceSuggestions.Select(Catalog, [Tile("Lokale Modelle", "ki")], [], new BlockReddit());

        Assert.Equal(["HN"], list.Select(s => s.Label));
    }

    [Fact]
    public void Bereich_schraenkt_ein_und_unbekannter_Bereich_ist_leer()
    {
        Interest[] selected = [Tile("Lokale Modelle", "ki"), Tile("Landtechnik", "agrar")];

        Assert.Equal(["profi"], SourceSuggestions.Select(Catalog, selected, [], areaKey: "agrar").Select(s => s.Label));
        Assert.Empty(SourceSuggestions.Select(Catalog, selected, [], areaKey: "sport"));
    }

    [Fact]
    public void Dienst_liest_Auswahl_und_Quellen_aus_der_Datenbank_und_meldet_den_Stand_je_Bereich()
    {
        var interests = new InterestRepository(Database);
        var sources = new SourceRepository(Database);
        interests.Add(Tile("Lokale Modelle", "ki"));
        sources.Add(new Source { Type = SourceType.HnStories, Value = "100" });
        var service = new SourceSuggestions(sources, interests, catalog: Catalog);

        Assert.Equal(2, service.List().Count);
        Assert.Equal((2, 1), service.AreaState(TopicAreas.Find("ki")!));
        Assert.Equal((0, 0), service.AreaState(TopicAreas.Find("agrar")!));
    }

    [Fact]
    public void Echter_Katalog_liefert_fuer_jede_Kachel_mindestens_einen_Vorschlag()
    {
        foreach (var tile in TopicAreas.Tiles())
        {
            var list = SourceSuggestions.Select(SourceCatalogData.Default, [tile with { Selected = true }], []);
            Assert.Contains(list, s => s.Tiles.Contains(tile.Name));
        }
    }

    private sealed class BlockReddit : ISourceSuggestionFilter
    {
        public bool Allows(SourceType type, string normalizedValue) => type != SourceType.Reddit;
    }
}
