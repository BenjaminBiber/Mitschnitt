using Mitschnitt.Core.Bridge;
using Mitschnitt.Core.Interests;
using Mitschnitt.Core.Sources;
using Mitschnitt.Core.Storage.Repositories;
using Mitschnitt.Core.Tests.Storage;

namespace Mitschnitt.Core.Tests.Sources;

public sealed class SourceCatalogTests : TempDatabase
{
    private readonly SourceRepository _sources;
    private readonly FindingRepository _findings;
    private readonly SourceBlockRepository _blocks;
    private readonly SourceCatalog _catalog;

    public SourceCatalogTests()
    {
        _sources = new SourceRepository(Database);
        _findings = new FindingRepository(Database);
        _blocks = new SourceBlockRepository(Database);
        _catalog = new SourceCatalog(_sources, _findings, _blocks);
    }

    private long Block(SourceBlockKind kind, string value) => _blocks.Add(new SourceBlock { Kind = kind, Value = value, CreatedAt = T0 })!.Value;

    [Fact]
    public void Anlegen_bereinigt_Wert_und_setzt_Showcase_nach_Typ()
    {
        var reddit = _catalog.Add("REDDIT", new SourceInput("r/LocalLLaMA", " "));
        var github = _catalog.Add("GITHUB_SEARCH", new SourceInput("topic:mcp", "GitHub: MCP"));
        var feed = _catalog.Add("FEED", new SourceInput("https://a.example/feed", IsShowcaseSource: true));

        Assert.Equal("LocalLLaMA", reddit.Value);
        Assert.Null(reddit.Label);
        Assert.True(reddit.Enabled);
        Assert.False(reddit.IsShowcaseSource);
        Assert.Equal("WEB_SEARCH", reddit.FetchPath);
        Assert.True(github.IsShowcaseSource);
        Assert.Equal("DIRECT", github.FetchPath);
        Assert.True(feed.IsShowcaseSource);
        Assert.Equal("LocalLLaMA", _sources.Get(reddit.Id)!.Value);
    }

    [Fact]
    public void Anlegen_mit_ungueltigem_Wert_oder_Typ_ist_VALIDATION_und_speichert_nichts()
    {
        Assert.Equal(BridgeErrorCodes.Validation, Assert.Throws<BridgeException>(() => _catalog.Add("FEED", new SourceInput("kein link"))).Code);
        Assert.Equal(BridgeErrorCodes.Validation, Assert.Throws<BridgeException>(() => _catalog.Add("RSS", new SourceInput("https://a.b/"))).Code);
        Assert.Empty(_sources.List());
    }

    [Fact]
    public void Doppelte_Quelle_ist_CONFLICT()
    {
        _catalog.Add("X_ACCOUNT", new SourceInput("@simonw"));

        var error = Assert.Throws<BridgeException>(() => _catalog.Add("X_ACCOUNT", new SourceInput("https://x.com/SimonW")));

        Assert.Equal(BridgeErrorCodes.Conflict, error.Code);
    }

    [Fact]
    public void Liste_nach_Typ_mit_letztem_Abruf_Fehler_und_Abrufweg()
    {
        var x = _catalog.Add("X_ACCOUNT", new SourceInput("simonw"));
        var hnB = _catalog.Add("HN_STORIES", new SourceInput("200", "b"));
        var hnA = _catalog.Add("HN_STORIES", new SourceInput("100", "a"));
        _sources.RecordFetch(x.Id, null, T0, "Websuche ohne Treffer");
        _findings.AddIfNew(Finding(x.Id, "1", T0.AddHours(-1), FetchPath.WebSearch));
        _findings.AddIfNew(Finding(x.Id, "2", T0, FetchPath.XApi));

        var list = _catalog.List();

        Assert.Equal([hnA.Id, hnB.Id, x.Id], list.Select(s => s.Id));
        var view = list[2];
        Assert.Equal("X_ACCOUNT", view.Type);
        Assert.Equal(T0, view.LastFetchedAt);
        Assert.Equal("Websuche ohne Treffer", view.LastError);
        Assert.Equal("WEB_SEARCH", view.FetchPath);
        Assert.Equal("X_API", view.LastFetchPath);
        Assert.Null(list[0].LastFetchPath);
    }

    [Fact]
    public void Schalten_und_Loeschen()
    {
        var source = _catalog.Add("HN_SHOW", new SourceInput("30"));

        Assert.False(_catalog.SetEnabled(source.Id, false).Enabled);
        Assert.Empty(_sources.ListEnabled());
        Assert.True(_catalog.SetEnabled(source.Id, true).Enabled);

        _catalog.Delete(source.Id);
        Assert.Empty(_catalog.List());
        Assert.Equal(BridgeErrorCodes.NotFound, Assert.Throws<BridgeException>(() => _catalog.Delete(source.Id)).Code);
        Assert.Equal(BridgeErrorCodes.NotFound, Assert.Throws<BridgeException>(() => _catalog.SetEnabled(source.Id, true)).Code);
    }

    [Fact]
    public void Aendern_mit_neuem_Wert_setzt_Cursor_und_Fehler_zurueck()
    {
        var source = _catalog.Add("REDDIT", new SourceInput("ClaudeAI"));
        _sources.RecordFetch(source.Id, "{\"since\":1}", T0, "kaputt");

        var same = _catalog.Update(source.Id, new SourceInput("r/ClaudeAI", "Claude"));
        Assert.Equal("Claude", same.Label);
        Assert.Equal("kaputt", same.LastError);
        Assert.Equal("{\"since\":1}", _sources.Get(source.Id)!.Cursor);

        var changed = _catalog.Update(source.Id, new SourceInput("LocalLLaMA", "Claude"));
        Assert.Equal("LocalLLaMA", changed.Value);
        Assert.Null(changed.LastError);
        Assert.Null(_sources.Get(source.Id)!.Cursor);
        Assert.Equal(T0, changed.LastFetchedAt);
    }

    [Fact]
    public void Aendern_auf_vorhandene_Quelle_ist_CONFLICT()
    {
        _catalog.Add("REDDIT", new SourceInput("ClaudeAI"));
        var other = _catalog.Add("REDDIT", new SourceInput("LocalLLaMA"));

        Assert.Equal(BridgeErrorCodes.Conflict, Assert.Throws<BridgeException>(() => _catalog.Update(other.Id, new SourceInput("claudeai"))).Code);
        Assert.Equal(BridgeErrorCodes.NotFound, Assert.Throws<BridgeException>(() => _catalog.Update(999, new SourceInput("x_y"))).Code);
    }

    private static Finding Finding(long sourceId, string externalId, DateTimeOffset seen, FetchPath path) => new()
    {
        SourceId = sourceId, ExternalId = externalId, Url = "https://x/" + externalId, Title = "t", Text = "", FetchPath = path, FirstSeenAt = seen,
    };

    [Fact]
    public void Quellen_Paket_legt_nur_Fehlendes_an_und_meldet_den_Stand()
    {
        var area = TopicAreas.Find(TopicAreas.Agrar)!;
        _catalog.Add("REDDIT", new SourceInput("Farming", "Mein Name"));
        Assert.Equal((area.Sources.Count, area.Sources.Count - 1), _catalog.PackState(area));

        Assert.Equal(area.Sources.Count - 1, _catalog.AddPack("agrar"));

        Assert.Equal((area.Sources.Count, 0), _catalog.PackState(area));
        Assert.Equal(0, _catalog.AddPack("agrar"));
        var all = _sources.List();
        Assert.Equal(area.Sources.Count, all.Count);
        Assert.All(all, s => Assert.True(s.Enabled));
        Assert.Equal("Mein Name", all.Single(s => s.Type == SourceType.Reddit && s.Value == "Farming").Label);

        var error = Assert.Throws<BridgeException>(() => _catalog.AddPack("sport"));
        Assert.Equal(BridgeErrorCodes.Validation, error.Code);
    }

    [Fact]
    public void Gesperrte_Quelle_anlegen_ist_BLOCKED_und_speichert_nichts()
    {
        Block(SourceBlockKind.Subreddit, "localllama");
        Block(SourceBlockKind.Domain, "beispiel.de");

        var reddit = Assert.Throws<BridgeException>(() => _catalog.Add("REDDIT", new SourceInput("r/LocalLLaMA")));
        var feed = Assert.Throws<BridgeException>(() => _catalog.Add("FEED", new SourceInput("https://WWW.beispiel.de/feed")));

        Assert.Equal(BridgeErrorCodes.Blocked, reddit.Code);
        Assert.Contains("reddit.com/r/localllama", reddit.Message, StringComparison.Ordinal);
        Assert.Equal(BridgeErrorCodes.Blocked, feed.Code);
        Assert.Empty(_sources.List());
    }

    [Fact]
    public void Sperre_aufheben_und_anlegen_entfernt_alle_treffenden_Sperren()
    {
        Block(SourceBlockKind.Subreddit, "localllama");
        Block(SourceBlockKind.Domain, "reddit.com");
        Block(SourceBlockKind.Domain, "anderes.de");

        var view = _catalog.Add("REDDIT", new SourceInput("LocalLLaMA", Unblock: true));

        Assert.False(view.Blocked);
        Assert.Equal("anderes.de", Assert.Single(_blocks.List()).Value);
        Assert.Single(_sources.List());
    }

    [Fact]
    public void Aendern_auf_gesperrten_Wert_ist_BLOCKED_Anzeigename_aendern_nicht()
    {
        var feed = _catalog.Add("FEED", new SourceInput("https://a.example/feed"));
        Block(SourceBlockKind.Domain, "a.example");
        Block(SourceBlockKind.Domain, "b.example");

        var renamed = _catalog.Update(feed.Id, new SourceInput("https://a.example/feed", "Neu"));
        var error = Assert.Throws<BridgeException>(() => _catalog.Update(feed.Id, new SourceInput("https://b.example/feed")));

        Assert.Equal("Neu", renamed.Label);
        Assert.True(renamed.Blocked);
        Assert.Equal(BridgeErrorCodes.Blocked, error.Code);
        Assert.Equal("https://a.example/feed", _sources.Get(feed.Id)!.Value);
    }

    [Fact]
    public void Liste_markiert_gesperrte_Quellen_und_nach_dem_Aufheben_nicht_mehr()
    {
        var x = _catalog.Add("X_ACCOUNT", new SourceInput("@SimonW"));
        var hn = _catalog.Add("HN_STORIES", new SourceInput("100"));
        var id = Block(SourceBlockKind.XAccount, "simonw");

        Assert.True(_catalog.List().Single(s => s.Id == x.Id).Blocked);
        Assert.False(_catalog.List().Single(s => s.Id == hn.Id).Blocked);

        _blocks.Delete(id);

        Assert.All(_catalog.List(), s => Assert.False(s.Blocked));
    }

    [Fact]
    public void Quellen_Paket_ueberspringt_Gesperrtes()
    {
        var area = TopicAreas.Find("agrar")!;
        Block(SourceBlockKind.Subreddit, "farming");
        Block(SourceBlockKind.Domain, "agrarheute.com");

        Assert.Equal((area.Sources.Count - 2, area.Sources.Count - 2), _catalog.PackState(area));
        Assert.Equal(area.Sources.Count - 2, _catalog.AddPack("agrar"));

        Assert.DoesNotContain(_sources.List(), s => s.Value is "farming" or "https://www.agrarheute.com/rss");
        Assert.Equal((area.Sources.Count - 2, 0), _catalog.PackState(area));
    }
}
