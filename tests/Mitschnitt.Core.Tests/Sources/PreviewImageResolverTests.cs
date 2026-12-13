using System.Net;
using System.Text;
using Mitschnitt.Core.Sources;

namespace Mitschnitt.Core.Tests.Sources;

public class PreviewImageResolverTests
{
    private static readonly Uri Page = new("https://example.com/news/post");

    [Fact]
    public void OgImage_wird_gelesen()
    {
        var html = """<html><head><meta property="og:image" content="https://cdn.example.com/a.png"></head></html>""";

        Assert.Equal(new Uri("https://cdn.example.com/a.png"), PreviewImageResolver.ExtractFromHtml(html, Page));
    }

    [Fact]
    public void TwitterImage_wird_gelesen_wenn_kein_OgImage_da_ist()
    {
        var html = """<head><meta name="twitter:image" content="https://cdn.example.com/t.jpg"></head>""";

        Assert.Equal(new Uri("https://cdn.example.com/t.jpg"), PreviewImageResolver.ExtractFromHtml(html, Page));
    }

    [Fact]
    public void OgImage_hat_Vorrang_vor_TwitterImage()
    {
        var html = """
            <head>
              <meta name="twitter:image" content="https://cdn.example.com/t.jpg">
              <meta property="og:image" content="https://cdn.example.com/o.jpg">
            </head>
            """;

        Assert.Equal(new Uri("https://cdn.example.com/o.jpg"), PreviewImageResolver.ExtractFromHtml(html, Page));
    }

    [Fact]
    public void Attributreihenfolge_Gross_Kleinschreibung_und_Hochkommas_sind_egal()
    {
        var html = "<HEAD><META CONTENT='https://cdn.example.com/x.png' PROPERTY='og:image' /></HEAD>";

        Assert.Equal(new Uri("https://cdn.example.com/x.png"), PreviewImageResolver.ExtractFromHtml(html, Page));
    }

    [Fact]
    public void Relative_URL_wird_gegen_die_Seite_aufgeloest()
    {
        var html = """<head><meta property="og:image" content="/img/cover.png"></head>""";

        Assert.Equal(new Uri("https://example.com/img/cover.png"), PreviewImageResolver.ExtractFromHtml(html, Page));
    }

    [Fact]
    public void HTML_Entitaeten_in_der_URL_werden_dekodiert()
    {
        var html = """<head><meta property="og:image" content="https://cdn.example.com/a.png?x=1&amp;y=2"></head>""";

        Assert.Equal(new Uri("https://cdn.example.com/a.png?x=1&y=2"), PreviewImageResolver.ExtractFromHtml(html, Page));
    }

    [Fact]
    public void Fehlende_Angabe_ergibt_null()
    {
        var html = """<head><title>Ohne Bild</title><meta name="description" content="x"></head>""";

        Assert.Null(PreviewImageResolver.ExtractFromHtml(html, Page));
    }

    [Fact]
    public void Leere_Angabe_ergibt_null()
    {
        var html = """<head><meta property="og:image" content=""></head>""";

        Assert.Null(PreviewImageResolver.ExtractFromHtml(html, Page));
    }

    [Fact]
    public void Leeres_OgImage_faellt_auf_TwitterImage_zurueck()
    {
        var html = """
            <head>
              <meta property="og:image" content="">
              <meta name="twitter:image" content="https://cdn.example.com/t.jpg">
            </head>
            """;

        Assert.Equal(new Uri("https://cdn.example.com/t.jpg"), PreviewImageResolver.ExtractFromHtml(html, Page));
    }

    [Theory]
    [InlineData("data:image/png;base64,AAAA")]
    [InlineData("javascript:alert(1)")]
    [InlineData("ftp://example.com/a.png")]
    public void Nicht_http_URLs_werden_abgelehnt(string content)
    {
        var html = $"""<head><meta property="og:image" content="{content}"></head>""";

        Assert.Null(PreviewImageResolver.ExtractFromHtml(html, Page));
    }

    [Fact]
    public void Auskommentierte_Meta_Tags_und_Tags_im_Body_zaehlen_nicht()
    {
        var html = """
            <head><!-- <meta property="og:image" content="https://cdn.example.com/alt.png"> --></head>
            <body><meta property="og:image" content="https://cdn.example.com/body.png"></body>
            """;

        Assert.Null(PreviewImageResolver.ExtractFromHtml(html, Page));
    }

    [Fact]
    public async Task ResolveAsync_liefert_URL_aus_der_abgerufenen_Seite()
    {
        var resolver = Create(_ => Html("""<head><meta property="og:image" content="/cover.png"></head>"""));

        Assert.Equal(new Uri("https://example.com/cover.png"), await resolver.ResolveAsync(Page, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task ResolveAsync_loest_relative_URL_gegen_die_Weiterleitungsadresse_auf()
    {
        var final = new Uri("https://other.example.org/p/1");
        var resolver = Create(_ =>
        {
            var response = Html("""<head><meta property="og:image" content="cover.png"></head>""");
            response.RequestMessage = new HttpRequestMessage(HttpMethod.Get, final);
            return response;
        });

        Assert.Equal(new Uri("https://other.example.org/p/cover.png"), await resolver.ResolveAsync(Page, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task ResolveAsync_ergibt_null_bei_HTTP_Fehler()
    {
        var resolver = Create(_ => new HttpResponseMessage(HttpStatusCode.NotFound));

        Assert.Null(await resolver.ResolveAsync(Page, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task ResolveAsync_ergibt_null_bei_Netzwerkfehler()
    {
        var resolver = Create(_ => throw new HttpRequestException("offline"));

        Assert.Null(await resolver.ResolveAsync(Page, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task ResolveAsync_ergibt_null_bei_Seite_ohne_Bild()
    {
        var resolver = Create(_ => Html("<head><title>x</title></head>"));

        Assert.Null(await resolver.ResolveAsync(Page, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task ResolveAsync_ruft_Nicht_http_Adressen_nicht_ab()
    {
        var called = false;
        var resolver = Create(_ =>
        {
            called = true;
            return Html("");
        });

        Assert.Null(await resolver.ResolveAsync(new Uri("file:///C:/secret.html"), TestContext.Current.CancellationToken));
        Assert.False(called);
    }

    [Fact]
    public async Task ResolveAsync_reicht_Abbruch_des_Aufrufers_weiter()
    {
        var resolver = Create(_ => Html(""));
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => resolver.ResolveAsync(Page, cts.Token));
    }

    private static PreviewImageResolver Create(Func<HttpRequestMessage, HttpResponseMessage> handler) =>
        new(new HttpClient(new FakeHandler(handler)));

    private static HttpResponseMessage Html(string body) => new(HttpStatusCode.OK)
    {
        Content = new StringContent(body, Encoding.UTF8, "text/html"),
    };

    private sealed class FakeHandler : HttpMessageHandler
    {
        private readonly Func<HttpRequestMessage, HttpResponseMessage> _handler;

        public FakeHandler(Func<HttpRequestMessage, HttpResponseMessage> handler)
        {
            _handler = handler;
        }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var response = _handler(request);
            response.RequestMessage ??= request;
            return Task.FromResult(response);
        }
    }
}
