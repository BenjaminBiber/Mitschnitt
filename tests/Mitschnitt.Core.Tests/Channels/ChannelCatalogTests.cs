using Mitschnitt.Core.Bridge;
using Mitschnitt.Core.Channels;
using Mitschnitt.Core.Interests;
using Mitschnitt.Core.Storage.Repositories;
using Mitschnitt.Core.Tests.Storage;

namespace Mitschnitt.Core.Tests.Channels;

public sealed class ChannelCatalogTests : TempDatabase
{
    private ChannelCatalog Catalog => new(new ChannelRepository(Database), Interests, Sources, Assignments);

    private InterestRepository Interests => new(Database);

    private SourceRepository Sources => new(Database);

    private SourceChannelRepository Assignments => new(Database);

    private static string CodeOf(Action action) => Assert.Throws<BridgeException>(action).Code;

    [Fact]
    public void Freier_Kanal_ist_sofort_aktiv_und_ohne_Stichworte()
    {
        var channel = Catalog.Add("  Motorsport ", " Formel 1 und Langstrecke ");

        Assert.Equal("Motorsport", channel.Name);
        Assert.Equal("Formel 1 und Langstrecke", channel.Perspective);
        Assert.True(channel.Active);
        Assert.Equal("NORMAL", channel.Priority);
        Assert.Null(channel.TemplateKey);
        Assert.Empty(Interests.ListByChannel(channel.Id));
        Assert.True(channel.Unsupplied);
    }

    [Fact]
    public void Vorlage_bringt_Blickwinkel_und_Kacheln_mit_und_laesst_sich_mehrfach_nutzen()
    {
        var template = TopicAreas.Find("agrar")!;

        var first = Catalog.Add(null, null, "agrar");
        var second = Catalog.Add("Nebenerwerb", "Kleine Flächen", "agrar");

        Assert.Equal(template.Name, first.Name);
        Assert.Equal(template.Audience, first.Perspective);
        Assert.Equal(template.Tiles.Select(t => t.Name), Interests.ListByChannel(first.Id).Select(i => i.Name));
        Assert.All(Interests.ListByChannel(second.Id), i => Assert.False(i.Selected));
        Assert.Equal("Kleine Flächen", second.Perspective);
        Assert.True(Catalog.Templates().Single(t => t.Key == "agrar").Exists);
        Assert.False(Catalog.Templates().Single(t => t.Key == "ki").Exists);
        Assert.Equal(BridgeErrorCodes.Validation, CodeOf(() => Catalog.Add("x", null, "sport")));
    }

    [Fact]
    public void Namen_sind_Pflicht_begrenzt_und_eindeutig()
    {
        var channel = Catalog.Add("Motorsport", null);
        var other = Catalog.Add("Hof", null);

        Assert.Equal(BridgeErrorCodes.Validation, CodeOf(() => Catalog.Add(" ", null)));
        Assert.Equal(BridgeErrorCodes.Validation, CodeOf(() => Catalog.Add(new string('a', ChannelCatalog.MaxNameLength + 1), null)));
        Assert.Equal(BridgeErrorCodes.Validation, CodeOf(() => Catalog.Add("x", new string('a', ChannelCatalog.MaxPerspectiveLength + 1))));
        Assert.Equal(BridgeErrorCodes.Validation, CodeOf(() => Catalog.Add("MOTORSPORT", null)));
        Assert.Equal(BridgeErrorCodes.Validation, CodeOf(() => Catalog.Update(other.Id, new ChannelInput { Name = "motorsport" })));
        Assert.Equal("motorsport", Catalog.Update(channel.Id, new ChannelInput { Name = "motorsport" }).Name);
    }

    [Fact]
    public void Aendern_uebernimmt_Schwellen_und_laesst_Wichtigkeit_und_Pause_stehen()
    {
        var id = Catalog.Add("Motorsport", null).Id;
        Catalog.SetPriority(id, ChannelPriority.High);
        Catalog.SetActive(id, false);

        var updated = Catalog.Update(id, new ChannelInput
        {
            Name = "Motorsport", Perspective = "F1", MinScore = 0, FreshnessDays = 30, MaxOverviewItems = 50, MaxBriefs = 0, SearchEnabled = true,
        });

        Assert.Equal(("HIGH", false, 0, 30, 50, 0, true),
            (updated.Priority, updated.Active, updated.MinScore, updated.FreshnessDays, updated.MaxOverviewItems, updated.MaxBriefs, updated.SearchEnabled));
        Assert.False(updated.Unsupplied);
        Assert.Equal(BridgeErrorCodes.Validation, CodeOf(() => Catalog.Update(id, new ChannelInput { Name = "M", MinScore = 101 })));
        Assert.Equal(BridgeErrorCodes.Validation, CodeOf(() => Catalog.Update(id, new ChannelInput { Name = "M", FreshnessDays = 0 })));
        Assert.Equal(BridgeErrorCodes.Validation, CodeOf(() => Catalog.Update(id, new ChannelInput { Name = "M", MaxOverviewItems = 51 })));
        Assert.Equal(BridgeErrorCodes.Validation, CodeOf(() => Catalog.Update(id, new ChannelInput { Name = "M", MaxBriefs = -1 })));
    }

    [Fact]
    public void Loeschen_behaelt_Quellen_und_ihre_uebrigen_Zuordnungen()
    {
        var first = Catalog.Add("Motorsport", null);
        var second = Catalog.Add("Hof", null);
        Interests.Add(new Interest { ChannelId = first.Id, Name = "Formel 1", Selected = true });
        var shared = Sources.Add(new Source { Type = SourceType.Feed, Value = "https://a.example", Label = "A" });
        var only = Sources.Add(new Source { Type = SourceType.Feed, Value = "https://b.example", Label = "B" });
        Assignments.SetForSource(shared, [first.Id, second.Id]);
        Assert.Equal(1, Catalog.SetSources(first.Id, [shared, only]).SoleSourceCount);

        Catalog.Delete(first.Id);

        Assert.Equal([second.Id], Assignments.ListBySource(shared));
        Assert.Empty(Assignments.ListBySource(only));
        Assert.Equal(2, Sources.List().Count);
        Assert.Empty(Interests.List());
        Assert.Equal(BridgeErrorCodes.NotFound, CodeOf(() => Catalog.Delete(first.Id)));
    }

    [Fact]
    public void Zaehlt_nur_Quellen_die_fuer_den_Kanal_liefern()
    {
        var first = Catalog.Add("Motorsport", null);
        var second = Catalog.Add("Hof", null);
        var forAll = Sources.Add(new Source { Type = SourceType.Feed, Value = "https://a.example", Label = "A" });
        var own = Sources.Add(new Source { Type = SourceType.Feed, Value = "https://b.example", Label = "B" });
        Sources.Add(new Source { Type = SourceType.Feed, Value = "https://c.example", Label = "C", Enabled = false });
        Catalog.SetSources(first.Id, [own]);

        var views = Catalog.List();

        Assert.Equal(2, views.Single(v => v.Id == first.Id).SourceCount);
        Assert.Equal([own], views.Single(v => v.Id == first.Id).AssignedSourceIds);
        Assert.Equal(1, views.Single(v => v.Id == second.Id).SourceCount);
        Assert.Equal(BridgeErrorCodes.NotFound, CodeOf(() => Catalog.SetSources(first.Id, [forAll, 999])));
    }
}
