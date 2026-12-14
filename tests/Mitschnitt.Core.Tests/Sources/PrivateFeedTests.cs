using System.Net;
using Microsoft.Extensions.Time.Testing;
using Mitschnitt.Core.Sources;
using Mitschnitt.Core.Storage.Repositories;

namespace Mitschnitt.Core.Tests.Sources;

public sealed class PrivateFeedTests
{
    private const string Secret = "https://beispiel.substack.com/feed?token=GEHEIM-123456";

    internal const string Rss = """
        <?xml version="1.0"?>
        <rss version="2.0"><channel><title>Abo</title>
          <item><title>Ausgabe 12</title><link>https://beispiel.substack.com/p/ausgabe-12</link><guid>a12</guid>
            <description>Inhalt nur für Abonnenten</description><pubDate>Sat, 28 Feb 2026 10:00:00 GMT</pubDate></item>
        </channel></rss>
        """;

    [Fact]
    public void Verweis_und_Geheimnisname()
    {
        var reference = PrivateFeed.NewReference();

        Assert.True(PrivateFeed.IsReference(reference));
        Assert.StartsWith("feed:", PrivateFeed.SecretService(reference), StringComparison.Ordinal);
        Assert.NotEqual(reference, PrivateFeed.NewReference());
        Assert.False(PrivateFeed.IsReference("https://a.example/feed"));
        Assert.False(PrivateFeed.IsReference("privat:"));
        Assert.Throws<ArgumentException>(() => PrivateFeed.SecretService("https://a.example/feed"));
    }

    [Fact]
    public void Redact_entfernt_die_Adresse_in_jeder_Form()
    {
        var text = $"Fehler bei {Secret}, kodiert {Uri.EscapeDataString(Secret)}, ohne Schema beispiel.substack.com/feed?token=GEHEIM-123456, nur token=GEHEIM-123456";

        var redacted = PrivateFeed.Redact(text, Secret);

        Assert.DoesNotContain("GEHEIM", redacted, StringComparison.Ordinal);
        Assert.Contains(PrivateFeed.Placeholder, redacted, StringComparison.Ordinal);
        Assert.Equal("ohne Adresse", PrivateFeed.Redact("ohne Adresse", Secret));
        Assert.Equal("", PrivateFeed.Redact(null, Secret));
    }

    [Fact]
    public void Host_nur_fuer_die_Anzeige()
    {
        Assert.Equal("beispiel.substack.com", PrivateFeed.Host(Secret));
        Assert.Null(PrivateFeed.Host("kein link"));
    }

    [Fact]
    public async Task FeedSource_liest_die_Adresse_aus_dem_Schluesselspeicher()
    {
        var handler = new FakeHttpHandler(_ => FakeHttpHandler.Ok(Rss));
        var secrets = new MemorySecretStore();
        var reference = PrivateFeed.NewReference();
        secrets.Set(PrivateFeed.SecretService(reference), Secret);
        var source = new FeedSource(handler.Client(), new FakeTimeProvider(), secrets.Get);

        var result = await source.FetchAsync(new Source { Id = 1, Type = SourceType.Feed, Value = reference }, TestContext.Current.CancellationToken);

        Assert.Equal(Secret, handler.Requests.Single().RequestUri!.AbsoluteUri);
        var finding = Assert.Single(result.Findings);
        Assert.Equal("https://beispiel.substack.com/p/ausgabe-12", finding.Url);
        Assert.Equal("Inhalt nur für Abonnenten", finding.Text);
    }

    [Fact]
    public async Task FeedSource_meldet_Fehler_ohne_Adresse()
    {
        var handler = new FakeHttpHandler(_ => throw new HttpRequestException($"Verbindung zu {Secret} abgelehnt", null, HttpStatusCode.Forbidden));
        var secrets = new MemorySecretStore();
        var reference = PrivateFeed.NewReference();
        secrets.Set(PrivateFeed.SecretService(reference), Secret);
        var source = new FeedSource(handler.Client(), new FakeTimeProvider(), secrets.Get);

        var error = await Assert.ThrowsAsync<HttpRequestException>(() =>
            source.FetchAsync(new Source { Id = 1, Type = SourceType.Feed, Value = reference }, TestContext.Current.CancellationToken));

        Assert.DoesNotContain("GEHEIM", error.Message, StringComparison.Ordinal);
        Assert.Null(error.InnerException);
        Assert.Equal(HttpStatusCode.Forbidden, error.StatusCode);
    }

    [Fact]
    public async Task FeedSource_ohne_Geheimnis_bittet_um_neue_Adresse()
    {
        var source = new FeedSource(new FakeHttpHandler(_ => FakeHttpHandler.Ok(Rss)).Client(), new FakeTimeProvider(), new MemorySecretStore().Get);

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            source.FetchAsync(new Source { Id = 1, Type = SourceType.Feed, Value = PrivateFeed.NewReference() }, TestContext.Current.CancellationToken));

        Assert.Equal(PrivateFeed.MissingMessage, error.Message);
    }
}
