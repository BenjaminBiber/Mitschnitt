using System.Net;
using System.Text;
using Mitschnitt.Core.Sources;
using Mitschnitt.Core.Storage.Repositories;

namespace Mitschnitt.Core.Tests.Sources;

public sealed class SourceProbeTests
{
    private const string Url = "https://a.example/feed?token=GEHEIM";

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private static SourceProbe Probe(Func<HttpRequestMessage, HttpResponseMessage> respond) =>
        new(new FakeHttpHandler(respond).Client(), TimeSpan.FromSeconds(5));

    [Fact]
    public async Task Feed_ist_lesbar_und_nennt_die_Zahl_der_Eintraege()
    {
        var result = await Probe(_ => FakeHttpHandler.Ok(PrivateFeedTests.Rss)).ProbeAsync(SourceType.Feed, Url, Token);

        Assert.Equal(new ProbeResult(true, "Feed lesbar, 1 Eintrag."), result);
    }

    [Fact]
    public async Task Html_statt_Feed_und_kaputtes_XML_sind_kein_Feed()
    {
        var html = await Probe(_ => FakeHttpHandler.Ok("<html><body>Login</body></html>")).ProbeAsync(SourceType.Feed, Url, Token);
        var broken = await Probe(_ => FakeHttpHandler.Ok("<rss><channel>")).ProbeAsync(SourceType.Feed, Url, Token);

        Assert.False(html.Ok);
        Assert.False(broken.Ok);
        Assert.Contains("Feed", broken.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Seite_braucht_HTML()
    {
        var page = await Probe(_ => new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("<p>x</p>", Encoding.UTF8, "text/html") })
            .ProbeAsync(SourceType.PageWatch, "https://a.example/", Token);
        var json = await Probe(_ => FakeHttpHandler.Json("{}")).ProbeAsync(SourceType.PageWatch, "https://a.example/", Token);

        Assert.True(page.Ok);
        Assert.False(json.Ok);
    }

    [Theory]
    [InlineData(HttpStatusCode.NotFound, "404")]
    [InlineData(HttpStatusCode.Forbidden, "403")]
    [InlineData(HttpStatusCode.BadGateway, "502")]
    public async Task Fehlerstatus_ohne_Adresse(HttpStatusCode status, string code)
    {
        var result = await Probe(_ => new HttpResponseMessage(status)).ProbeAsync(SourceType.Feed, Url, Token);

        Assert.False(result.Ok);
        Assert.Contains(code, result.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("GEHEIM", result.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Netzfehler_und_ungueltige_Adresse()
    {
        var down = await Probe(_ => throw new HttpRequestException($"weg: {Url}")).ProbeAsync(SourceType.Feed, Url, Token);
        var invalid = await Probe(_ => FakeHttpHandler.Ok("")).ProbeAsync(SourceType.Feed, "ftp://a.example/", Token);

        Assert.Equal(new ProbeResult(false, "Server nicht erreichbar."), down);
        Assert.False(invalid.Ok);
    }
}
