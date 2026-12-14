using Mitschnitt.Core.Bridge;
using Mitschnitt.Core.Sources;
using Mitschnitt.Core.Storage.Repositories;
using Mitschnitt.Core.Tests.Storage;

namespace Mitschnitt.Core.Tests.Sources;

public sealed class SourceCatalogPrivateFeedTests : TempDatabase
{
    private const string Secret = "https://beispiel.substack.com/feed?token=GEHEIM-123456";

    private readonly SourceRepository _sources;
    private readonly MemorySecretStore _secrets = new();
    private readonly FakeProbe _probe = new();
    private readonly SourceCatalog _catalog;

    public SourceCatalogPrivateFeedTests()
    {
        _sources = new SourceRepository(Database);
        _catalog = new SourceCatalog(_sources, new FindingRepository(Database), _secrets, _probe);
    }

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Anlegen_legt_die_Adresse_nur_im_Schluesselspeicher_ab()
    {
        var view = await _catalog.AddPrivateFeedAsync(Secret, "Platformer (Abo)", Token);

        Assert.True(view.IsPrivate);
        Assert.Equal("beispiel.substack.com", view.Host);
        Assert.True(PrivateFeed.IsReference(view.Value));
        var stored = _sources.Get(view.Id)!;
        Assert.Equal(SourceType.Feed, stored.Type);
        Assert.DoesNotContain("GEHEIM", stored.Value, StringComparison.Ordinal);
        Assert.Equal("Platformer (Abo)", stored.Label);
        Assert.Equal(Secret, _secrets.Get(PrivateFeed.SecretService(stored.Value)));
        Assert.Equal([Secret], _probe.Urls);

        // Auch die Liste für die Oberfläche nennt die Adresse nicht.
        Assert.All(_catalog.List(), s => Assert.DoesNotContain("GEHEIM", s.Value + s.Label + s.Host, StringComparison.Ordinal));
    }

    [Fact]
    public async Task Name_Pflicht_ungueltige_Adresse_und_nicht_lesbarer_Feed_legen_nichts_an()
    {
        Assert.Equal(BridgeErrorCodes.Validation, (await Assert.ThrowsAsync<BridgeException>(() => _catalog.AddPrivateFeedAsync(Secret, " ", Token))).Code);
        Assert.Equal(BridgeErrorCodes.Validation, (await Assert.ThrowsAsync<BridgeException>(() => _catalog.AddPrivateFeedAsync("kein link", "A", Token))).Code);

        _probe.Next = new ProbeResult(false, $"Antwort 403 für {Secret}");
        var error = await Assert.ThrowsAsync<BridgeException>(() => _catalog.AddPrivateFeedAsync(Secret, "A", Token));

        Assert.Equal(BridgeErrorCodes.Validation, error.Code);
        Assert.StartsWith("Feed nicht lesbar: Antwort 403", error.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("GEHEIM", error.Message, StringComparison.Ordinal);
        Assert.Empty(_sources.List());
    }

    [Fact]
    public async Task Derselbe_Feed_zweimal_oder_als_oeffentlicher_Feed_ist_CONFLICT()
    {
        await _catalog.AddPrivateFeedAsync(Secret, "A", Token);
        _catalog.Add("FEED", new SourceInput("https://offen.example/feed"));

        Assert.Equal(BridgeErrorCodes.Conflict, (await Assert.ThrowsAsync<BridgeException>(() => _catalog.AddPrivateFeedAsync(Secret, "B", Token))).Code);
        Assert.Equal(BridgeErrorCodes.Conflict,
            (await Assert.ThrowsAsync<BridgeException>(() => _catalog.AddPrivateFeedAsync("https://offen.example/feed", "C", Token))).Code);
    }

    [Fact]
    public async Task Adresse_ersetzen_setzt_Cursor_und_Fehler_zurueck_Umbenennen_behaelt_den_Verweis()
    {
        var view = await _catalog.AddPrivateFeedAsync(Secret, "A", Token);
        _sources.Update(_sources.Get(view.Id)! with { Cursor = "{}", LastError = "alt" });
        const string next = "https://beispiel.substack.com/feed?token=NEU";

        var replaced = await _catalog.ReplacePrivateFeedAsync(view.Id, next, Token);

        Assert.Equal(view.Value, replaced.Value);
        Assert.Equal(next, _secrets.Get(PrivateFeed.SecretService(view.Value)));
        Assert.Null(_sources.Get(view.Id)!.Cursor);
        Assert.Null(_sources.Get(view.Id)!.LastError);

        var renamed = _catalog.Update(view.Id, new SourceInput(null, "Neuer Name"));
        Assert.Equal(view.Value, renamed.Value);
        Assert.Equal("Neuer Name", renamed.Label);

        var plain = _catalog.Add("FEED", new SourceInput("https://offen.example/feed"));
        Assert.Equal(BridgeErrorCodes.Validation,
            (await Assert.ThrowsAsync<BridgeException>(() => _catalog.ReplacePrivateFeedAsync(plain.Id, next, Token))).Code);
    }

    [Fact]
    public async Task Loeschen_entfernt_auch_das_Geheimnis()
    {
        var view = await _catalog.AddPrivateFeedAsync(Secret, "A", Token);

        _catalog.Delete(view.Id);

        Assert.Empty(_sources.List());
        Assert.False(_secrets.Has(PrivateFeed.SecretService(view.Value)));
    }

    [Fact]
    public void Verweis_laesst_sich_nicht_als_normale_Quelle_anlegen()
    {
        Assert.Equal(BridgeErrorCodes.Validation,
            Assert.Throws<BridgeException>(() => _catalog.Add("FEED", new SourceInput(PrivateFeed.NewReference()))).Code);
    }

    private sealed class FakeProbe : ISourceProbe
    {
        public ProbeResult Next { get; set; } = new(true, "Feed lesbar, 1 Eintrag.");

        public List<string> Urls { get; } = [];

        public Task<ProbeResult> ProbeAsync(SourceType type, string url, CancellationToken cancellationToken = default)
        {
            Urls.Add(url);
            return Task.FromResult(Next);
        }
    }
}
