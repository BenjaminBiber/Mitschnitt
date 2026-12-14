using Mitschnitt.Core.Interests;
using Mitschnitt.Core.Sources;
using Mitschnitt.Core.Storage.Repositories;

namespace Mitschnitt.Core.Tests.Interests;

public sealed class TopicAreasTests
{
    [Fact]
    public void Bereiche_haben_eindeutige_Schluessel_Kacheln_und_gueltige_Quellen()
    {
        Assert.Equal(["ki", "tech", "agrar"], TopicAreas.All.Select(a => a.Key));
        var names = TopicAreas.All.SelectMany(a => a.Tiles.Select(t => t.Name)).ToList();
        Assert.Equal(names.Count, names.Distinct(StringComparer.OrdinalIgnoreCase).Count());

        foreach (var area in TopicAreas.All)
        {
            Assert.NotEmpty(area.Tiles);
            Assert.NotEmpty(area.Sources);
            Assert.Equal(area.Sources.Count, area.Sources.Select(s => (s.Type, s.Value.ToLowerInvariant())).Distinct().Count());
            // Jede Quelle des Pakets besteht die Prüfung der Oberfläche und bleibt dabei unverändert.
            Assert.All(area.Sources, s => Assert.Equal(s.Value, SourceValidator.NormalizeValue(s.Type, s.Value)));
        }
    }

    [Fact]
    public void Find_ist_tolerant_und_kennt_Unbekanntes_nicht()
    {
        Assert.Equal("Landwirtschaft", TopicAreas.Find(" AGRAR ")!.Name);
        Assert.Null(TopicAreas.Find("sport"));
        Assert.Null(TopicAreas.Find(null));
    }

    [Fact]
    public void Profil_nennt_nur_Bereiche_mit_ausgewaehlten_Themen()
    {
        Interest[] interests =
        [
            new() { Name = "Neue Modelle", Predefined = true, Area = "ki", Selected = false },
            new() { Name = "Landtechnik", Description = "Traktoren", Predefined = true, Area = "agrar", Selected = true },
            new() { Name = "Kartoffelroder", Description = "Gebrauchte <Grimme>", Area = "agrar", Selected = true },
            new() { Name = "Barrierefreiheit", Selected = true },
        ];

        var profile = TopicAreas.Profile(interests);

        Assert.DoesNotContain("Bereich KI", profile);
        Assert.DoesNotContain("Neue Modelle", profile);
        Assert.Contains("- Bereich Landwirtschaft: " + TopicAreas.Find("agrar")!.Audience, profile);
        Assert.Contains("Gewählte Themen: Landtechnik; Kartoffelroder (Gebrauchte &lt;Grimme>).", profile);
        Assert.EndsWith("- Weitere Themen des Hörers: Barrierefreiheit.", profile);
    }

    [Fact]
    public void Profil_ohne_Auswahl_ist_der_neutrale_Hinweis()
    {
        Assert.Equal(TopicAreas.EmptyProfile, TopicAreas.Profile([new Interest { Name = "x", Area = "ki" }]));
    }
}
