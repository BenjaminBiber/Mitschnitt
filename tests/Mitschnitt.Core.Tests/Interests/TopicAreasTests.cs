using Mitschnitt.Core.Interests;

namespace Mitschnitt.Core.Tests.Interests;

public sealed class TopicAreasTests
{
    [Fact]
    public void Vorlagen_haben_eindeutige_Schluessel_und_Kacheln()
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
}
