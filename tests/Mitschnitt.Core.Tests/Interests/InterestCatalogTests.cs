using Mitschnitt.Core.Bridge;
using Mitschnitt.Core.Interests;
using Mitschnitt.Core.Storage.Repositories;
using Mitschnitt.Core.Tests.Storage;

namespace Mitschnitt.Core.Tests.Interests;

public sealed class InterestCatalogTests : TempDatabase
{
    private readonly InterestRepository _repository;
    private readonly InterestCatalog _catalog;
    private readonly long _channel;

    public InterestCatalogTests()
    {
        _channel = Database.AddChannel();
        _repository = new InterestRepository(Database);
        _catalog = new InterestCatalog(_repository, new ChannelRepository(Database));
    }

    [Fact]
    public void Liste_zeigt_vorgegebene_Kacheln_vor_eigenen_Themen()
    {
        var tile = _repository.Add(new Interest { ChannelId = _channel, Name = "MCP-Server", Predefined = true });
        var own = _catalog.Add(_channel, "Barrierefreiheit", null);
        var secondTile = _repository.Add(new Interest { ChannelId = _channel, Name = "Neue Modelle", Predefined = true });

        Assert.Equal([tile, secondTile, own.Id], _catalog.List().Select(i => i.Id));
    }

    [Fact]
    public void Eigenes_Thema_wird_bereinigt_angelegt_und_ist_ausgewaehlt()
    {
        var added = _catalog.Add(_channel, "  Barrierefreiheit  ", "  Screenreader und mehr ");

        var stored = _repository.Get(added.Id)!;
        Assert.Equal("Barrierefreiheit", stored.Name);
        Assert.Equal("Screenreader und mehr", stored.Description);
        Assert.True(stored.Selected);
        Assert.False(stored.Predefined);
        Assert.Equal(1.0, stored.Weight);
    }

    [Fact]
    public void Leere_Beschreibung_wird_zu_null()
    {
        Assert.Null(_catalog.Add(_channel, "Thema", "   ").Description);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Leerer_Name_ist_VALIDATION(string? name)
    {
        Assert.Equal(BridgeErrorCodes.Validation, Assert.Throws<BridgeException>(() => _catalog.Add(_channel, name, null)).Code);
    }

    [Fact]
    public void Zu_langer_Name_oder_zu_lange_Beschreibung_ist_VALIDATION()
    {
        Assert.Equal(BridgeErrorCodes.Validation,
            Assert.Throws<BridgeException>(() => _catalog.Add(_channel, new string('a', InterestCatalog.MaxNameLength + 1), null)).Code);
        Assert.Equal(BridgeErrorCodes.Validation,
            Assert.Throws<BridgeException>(() => _catalog.Add(_channel, "Thema", new string('a', InterestCatalog.MaxDescriptionLength + 1))).Code);
        _catalog.Add(_channel, new string('a', InterestCatalog.MaxNameLength), new string('b', InterestCatalog.MaxDescriptionLength));
    }

    [Fact]
    public void Name_ist_eindeutig_auch_gegen_die_Kacheln_und_ohne_Beachtung_der_Schreibweise()
    {
        _repository.Add(new Interest { ChannelId = _channel, Name = "MCP-Server", Predefined = true });
        _catalog.Add(_channel, "Barrierefreiheit", null);

        var tile = Assert.Throws<BridgeException>(() => _catalog.Add(_channel, " mcp-server ", null));
        var own = Assert.Throws<BridgeException>(() => _catalog.Add(_channel, "BARRIEREFREIHEIT", null));

        Assert.Equal(BridgeErrorCodes.Validation, tile.Code);
        Assert.Contains("MCP-Server".ToLowerInvariant(), tile.Message.ToLowerInvariant());
        Assert.Equal(BridgeErrorCodes.Validation, own.Code);
        Assert.Equal(2, _catalog.List().Count);
    }

    [Fact]
    public void Bearbeiten_aendert_Name_und_Beschreibung_aber_nicht_Auswahl_und_Gewicht()
    {
        var added = _catalog.Add(_channel, "Alt", "alt");
        _repository.SetWeight(added.Id, 1.4);
        _catalog.SetSelected(added.Id, false);

        var updated = _catalog.Update(added.Id, " Neu ", null);

        var stored = _repository.Get(added.Id)!;
        Assert.Equal(updated, stored);
        Assert.Equal("Neu", stored.Name);
        Assert.Null(stored.Description);
        Assert.False(stored.Selected);
        Assert.Equal(1.4, stored.Weight);
    }

    [Fact]
    public void Bearbeiten_mit_dem_eigenen_Namen_in_anderer_Schreibweise_ist_erlaubt()
    {
        var added = _catalog.Add(_channel, "Barrierefreiheit", null);

        Assert.Equal("barrierefreiheit", _catalog.Update(added.Id, "barrierefreiheit", null).Name);
    }

    [Fact]
    public void Bearbeiten_auf_den_Namen_eines_anderen_Themas_ist_VALIDATION()
    {
        _catalog.Add(_channel, "Eins", null);
        var second = _catalog.Add(_channel, "Zwei", null);

        var error = Assert.Throws<BridgeException>(() => _catalog.Update(second.Id, "eins", null));

        Assert.Equal(BridgeErrorCodes.Validation, error.Code);
        Assert.Equal("Zwei", _repository.Get(second.Id)!.Name);
    }

    [Fact]
    public void Vorgegebene_Kacheln_lassen_sich_weder_bearbeiten_noch_loeschen_aber_abwaehlen()
    {
        var id = _repository.Add(new Interest { ChannelId = _channel, Name = "MCP-Server", Predefined = true });

        Assert.Equal(BridgeErrorCodes.Conflict, Assert.Throws<BridgeException>(() => _catalog.Update(id, "Anders", null)).Code);
        Assert.Equal(BridgeErrorCodes.Conflict, Assert.Throws<BridgeException>(() => _catalog.Delete(id)).Code);

        Assert.True(_catalog.SetSelected(id, true).Selected);
        Assert.True(_repository.Get(id)!.Selected);
        Assert.False(_catalog.SetSelected(id, false).Selected);
        Assert.False(_repository.Get(id)!.Selected);
    }

    [Fact]
    public void Loeschen_entfernt_das_eigene_Thema_und_gibt_den_Namen_wieder_frei()
    {
        var added = _catalog.Add(_channel, "Barrierefreiheit", null);

        _catalog.Delete(added.Id);

        Assert.Null(_repository.Get(added.Id));
        _catalog.Add(_channel, "Barrierefreiheit", null);
    }

    [Fact]
    public void Unbekanntes_Thema_ist_NOT_FOUND()
    {
        Assert.Equal(BridgeErrorCodes.NotFound, Assert.Throws<BridgeException>(() => _catalog.Update(99, "x", null)).Code);
        Assert.Equal(BridgeErrorCodes.NotFound, Assert.Throws<BridgeException>(() => _catalog.Delete(99)).Code);
        Assert.Equal(BridgeErrorCodes.NotFound, Assert.Throws<BridgeException>(() => _catalog.SetSelected(99, true)).Code);
    }

    [Fact]
    public void Namen_sind_nur_je_Kanal_eindeutig_und_Themen_lassen_sich_umhaengen()
    {
        var other = Database.AddChannel("Hof");
        var own = _catalog.Add(_channel, "Kartoffelroder", null);
        var second = _catalog.Add(other, "Kartoffelroder", null);

        Assert.Equal(other, second.ChannelId);
        Assert.Throws<BridgeException>(() => _catalog.Update(own.Id, "Kartoffelroder", null, other));
        _catalog.Delete(second.Id);
        Assert.Equal(other, _catalog.Update(own.Id, "Kartoffelroder", null, other).ChannelId);
        Assert.Equal(other, _repository.Get(own.Id)!.ChannelId);
        Assert.Equal(BridgeErrorCodes.Validation, Assert.Throws<BridgeException>(() => _catalog.Add(999, "Fußball", null)).Code);
    }
}
