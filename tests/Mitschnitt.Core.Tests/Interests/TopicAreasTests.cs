using Mitschnitt.Core.Settings;
using Mitschnitt.Core.Interests;
using Mitschnitt.Core.Sources;
using Mitschnitt.Core.Storage.Repositories;

namespace Mitschnitt.Core.Tests.Interests;

public sealed class TopicAreasTests
{
    [Fact]
    public void Bereiche_haben_eindeutige_Schluessel_und_Kacheln()
    {
        Assert.Equal(["ki", "tech", "agrar"], TopicAreas.All.Select(a => a.Key));
        var names = TopicAreas.All.SelectMany(a => a.Tiles.Select(t => t.Name)).ToList();
        Assert.Equal(names.Count, names.Distinct(StringComparer.OrdinalIgnoreCase).Count());

        foreach (var area in TopicAreas.All)
        {
            Assert.NotEmpty(area.Tiles);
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
    public void Profil_nennt_wichtige_Bereiche_zuerst_und_unwichtige_zuletzt()
    {
        Interest[] interests =
        [
            new() { Name = "Neue Modelle", Predefined = true, Area = "ki", Selected = true },
            new() { Name = "Gadgets", Predefined = true, Area = "tech", Selected = true },
            new() { Name = "Landtechnik", Predefined = true, Area = "agrar", Selected = true },
        ];
        var priorities = new Dictionary<string, AreaPriority> { ["agrar"] = AreaPriority.High, ["ki"] = AreaPriority.Low };

        var lines = TopicAreas.Profile(interests, priorities).Split('\n');

        Assert.StartsWith("- Bereich Landwirtschaft (Schwerpunkt des Hörers): ", lines[0]);
        Assert.StartsWith("- Bereich Tech: ", lines[1]);
        Assert.StartsWith("- Bereich KI (nur nebenbei): ", lines[2]);
    }

    [Fact]
    public void Profil_ohne_Auswahl_ist_der_neutrale_Hinweis()
    {
        Assert.Equal(TopicAreas.EmptyProfile, TopicAreas.Profile([new Interest { Name = "x", Area = "ki" }]));
    }
}
