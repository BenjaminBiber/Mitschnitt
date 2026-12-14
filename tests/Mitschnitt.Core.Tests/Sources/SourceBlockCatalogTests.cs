using Mitschnitt.Core.Bridge;
using Mitschnitt.Core.Sources;
using Mitschnitt.Core.Storage.Repositories;
using Mitschnitt.Core.Tests.Storage;

namespace Mitschnitt.Core.Tests.Sources;

public sealed class SourceBlockCatalogTests : TempDatabase
{
    private readonly SourceRepository _sources;
    private readonly SourceBlockRepository _blocks;
    private readonly SourceBlockCatalog _catalog;

    public SourceBlockCatalogTests()
    {
        _sources = new SourceRepository(Database);
        _blocks = new SourceBlockRepository(Database);
        _catalog = new SourceBlockCatalog(_blocks, _sources);
    }

    [Fact]
    public void Hinzufuegen_normalisiert_und_speichert()
    {
        var block = _catalog.Add("DOMAIN", "https://WWW.Beispiel.de/pfad");

        Assert.Equal("DOMAIN", block.Kind);
        Assert.Equal("beispiel.de", block.Value);
        var stored = Assert.Single(_blocks.List());
        Assert.Equal(block.Id, stored.Id);
        Assert.Equal(SourceBlockKind.Domain, stored.Kind);
    }

    [Fact]
    public void Gleiche_Sperre_in_anderer_Schreibweise_ist_CONFLICT()
    {
        _catalog.Add("SUBREDDIT", "r/LocalLLaMA");

        var error = Assert.Throws<BridgeException>(() => _catalog.Add("SUBREDDIT", "localllama"));

        Assert.Equal(BridgeErrorCodes.Conflict, error.Code);
        Assert.Single(_catalog.List());
    }

    [Fact]
    public void Ungueltige_Eingaben_sind_VALIDATION()
    {
        Assert.Equal(BridgeErrorCodes.Validation, Assert.Throws<BridgeException>(() => _catalog.Add("KEYWORD", "ki")).Code);
        Assert.Equal(BridgeErrorCodes.Validation, Assert.Throws<BridgeException>(() => _catalog.Add("DOMAIN", "de")).Code);
        Assert.Empty(_blocks.List());
    }

    [Fact]
    public void Aufheben_entfernt_die_Sperre_und_unbekannte_ID_ist_NOT_FOUND()
    {
        var block = _catalog.Add("X_ACCOUNT", "@simonw");

        _catalog.Remove(block.Id);

        Assert.Empty(_catalog.List());
        Assert.Equal(BridgeErrorCodes.NotFound, Assert.Throws<BridgeException>(() => _catalog.Remove(block.Id)).Code);
    }

    [Theory]
    [InlineData(SourceType.Reddit, "LocalLLaMA", "SUBREDDIT", "localllama")]
    [InlineData(SourceType.XAccount, "SimonW", "X_ACCOUNT", "simonw")]
    [InlineData(SourceType.Feed, "https://www.beispiel.de/feed.xml", "DOMAIN", "beispiel.de")]
    [InlineData(SourceType.PageWatch, "https://blog.beispiel.de/news", "DOMAIN", "blog.beispiel.de")]
    public void Quelle_sperren_sperrt_Konto_oder_Domain(SourceType type, string value, string kind, string expected)
    {
        var id = _sources.Add(new Source { Type = type, Value = value });

        var block = _catalog.AddForSource(id);

        Assert.Equal(kind, block.Kind);
        Assert.Equal(expected, block.Value);
        Assert.True(_catalog.Snapshot().IsBlocked(_sources.Get(id)!));
    }

    [Fact]
    public void Quelle_ohne_sperrbare_Art_ist_VALIDATION_und_unbekannte_Quelle_NOT_FOUND()
    {
        var id = _sources.Add(new Source { Type = SourceType.HnStories, Value = "100" });

        Assert.Equal(BridgeErrorCodes.Validation, Assert.Throws<BridgeException>(() => _catalog.AddForSource(id)).Code);
        Assert.Equal(BridgeErrorCodes.NotFound, Assert.Throws<BridgeException>(() => _catalog.AddForSource(999)).Code);
    }

    [Fact]
    public void RemoveMatching_hebt_alle_treffenden_Sperren_auf()
    {
        _catalog.Add("SUBREDDIT", "LocalLLaMA");
        _catalog.Add("DOMAIN", "reddit.com");
        _catalog.Add("DOMAIN", "beispiel.de");
        var source = new Source { Type = SourceType.Reddit, Value = "LocalLLaMA" };

        Assert.Equal(2, _catalog.RemoveMatching(source));

        Assert.False(_catalog.Snapshot().IsBlocked(source));
        Assert.Equal("beispiel.de", Assert.Single(_catalog.List()).Value);
    }
}
