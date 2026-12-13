using System.Net;
using System.Net.Sockets;
using Mitschnitt.Content;

namespace Mitschnitt.Host.Tests.Content;

public sealed class LocalContentServerTests(ContentServerFixture fixture) : IClassFixture<ContentServerFixture>
{
    private readonly LocalContentServer _server = fixture.Server;

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public void Bindet_nur_an_127_0_0_1()
    {
        var address = Assert.Single(_server.BoundAddresses);
        Assert.StartsWith("http://127.0.0.1:", address, StringComparison.Ordinal);
        Assert.Equal("127.0.0.1", _server.Origin.Host);
        Assert.NotEqual(0, _server.Origin.Port);
    }

    [Fact]
    public async Task Ist_ueber_IPv6_Loopback_nicht_erreichbar()
    {
        if (!Socket.OSSupportsIPv6)
        {
            return;
        }

        using var tcp = new TcpClient(AddressFamily.InterNetworkV6);
        await Assert.ThrowsAnyAsync<SocketException>(() => tcp.ConnectAsync(IPAddress.IPv6Loopback, _server.Origin.Port, Token).AsTask());
    }

    [Fact]
    public async Task Startseite_mit_Kennzeichen_setzt_ein_strenges_Cookie()
    {
        using var client = ContentServerFixture.Client();

        using var response = await client.GetAsync(_server.StartUrl, Token);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var cookie = Assert.Single(response.Headers.GetValues("Set-Cookie"));
        Assert.StartsWith($"k={_server.Token}", cookie, StringComparison.Ordinal);
        Assert.Contains("httponly", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("samesite=strict", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Equal("text/html", response.Content.Headers.ContentType?.MediaType);
    }

    [Theory]
    [InlineData("/index.html")]
    [InlineData("/js/app.js")]
    [InlineData("/media/2026/folge%201.mp3")]
    public async Task Ohne_Kennzeichen_wird_abgelehnt(string path)
    {
        using var client = ContentServerFixture.Client();

        using var response = await client.GetAsync(new Uri(_server.Origin, path), Token);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Falsches_Kennzeichen_wird_abgelehnt()
    {
        using var client = ContentServerFixture.Client();
        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(_server.Origin, "/index.html?k=" + new string('0', 64)));
        request.Headers.Add("Cookie", "k=falsch");

        using var response = await client.SendAsync(request, Token);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Theory]
    [InlineData("localhost")]
    [InlineData("127.0.0.1")]
    [InlineData("evil.example")]
    public async Task Falscher_Host_Kopf_wird_abgelehnt(string host)
    {
        using var client = ContentServerFixture.Client();
        using var request = fixture.Get("/index.html");
        request.Headers.Host = host == "127.0.0.1" ? host : $"{host}:{_server.Origin.Port}";

        using var response = await client.SendAsync(request, Token);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Theory]
    [InlineData("POST")]
    [InlineData("PUT")]
    [InlineData("DELETE")]
    [InlineData("OPTIONS")]
    public async Task Nur_GET_und_HEAD(string method)
    {
        using var client = ContentServerFixture.Client();
        using var request = fixture.Get("/index.html", new HttpMethod(method));

        using var response = await client.SendAsync(request, Token);

        Assert.Equal(HttpStatusCode.MethodNotAllowed, response.StatusCode);
    }

    [Fact]
    public async Task HEAD_liefert_Laenge_ohne_Inhalt()
    {
        using var client = ContentServerFixture.Client();
        using var request = fixture.Get("/media/2026/folge%201.mp3", HttpMethod.Head);

        using var response = await client.SendAsync(request, Token);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(fixture.Audio.Length, response.Content.Headers.ContentLength);
    }

    [Theory]
    [InlineData("/js/app.js", "text/javascript")]
    [InlineData("/css/base.css", "text/css")]
    [InlineData("/fonts/Archivo.woff2", "font/woff2")]
    [InlineData("/img/logo.svg", "image/svg+xml")]
    [InlineData("/media/2026/folge%201.mp3", "audio/mpeg")]
    [InlineData("/", "text/html")]
    public async Task Inhaltstypen_stimmen(string path, string mediaType)
    {
        using var client = ContentServerFixture.Client();
        using var request = fixture.Get(path);

        using var response = await client.SendAsync(request, Token);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(mediaType, response.Content.Headers.ContentType?.MediaType);
        Assert.Equal("nosniff", Assert.Single(response.Headers.GetValues("X-Content-Type-Options")));
    }

    [Fact]
    public async Task Teilabruf_liefert_206_mit_Content_Range()
    {
        using var client = ContentServerFixture.Client();
        using var request = fixture.Get("/media/2026/folge%201.mp3");
        request.Headers.Range = new System.Net.Http.Headers.RangeHeaderValue(100, 199);

        using var response = await client.SendAsync(request, Token);

        Assert.Equal(HttpStatusCode.PartialContent, response.StatusCode);
        Assert.Equal("bytes 100-199/1000", response.Content.Headers.ContentRange?.ToString());
        Assert.Equal(fixture.Audio[100..200], await response.Content.ReadAsByteArrayAsync(Token));
    }

    [Fact]
    public async Task Teilabruf_mit_offenem_Ende()
    {
        using var client = ContentServerFixture.Client();
        using var request = fixture.Get("/media/2026/folge%201.mp3");
        request.Headers.Range = new System.Net.Http.Headers.RangeHeaderValue(900, null);

        using var response = await client.SendAsync(request, Token);

        Assert.Equal(HttpStatusCode.PartialContent, response.StatusCode);
        Assert.Equal("bytes 900-999/1000", response.Content.Headers.ContentRange?.ToString());
        Assert.Equal(100, (await response.Content.ReadAsByteArrayAsync(Token)).Length);
    }

    [Fact]
    public async Task Teilabruf_hinter_dem_Ende_liefert_416()
    {
        using var client = ContentServerFixture.Client();
        using var request = fixture.Get("/media/2026/folge%201.mp3");
        request.Headers.Range = new System.Net.Http.Headers.RangeHeaderValue(5000, 6000);

        using var response = await client.SendAsync(request, Token);

        Assert.Equal(HttpStatusCode.RequestedRangeNotSatisfiable, response.StatusCode);
    }

    [Theory]
    [InlineData("/../data/secrets.dat")]
    [InlineData("/%2e%2e/data/secrets.dat")]
    [InlineData("/media/../secrets.dat")]
    [InlineData("/media/%2e%2e/secrets.dat")]
    [InlineData("/media/..%2fsecrets.dat")]
    [InlineData("/media/..%5csecrets.dat")]
    [InlineData("/js/..%2f..%2fdata%2fsecrets.dat")]
    [InlineData("/media//etc/passwd")]
    public async Task Pfade_mit_Punkten_fuehren_nicht_hinaus(string rawPath)
    {
        var status = await fixture.RawStatusAsync(rawPath);

        Assert.True(status is HttpStatusCode.NotFound or HttpStatusCode.BadRequest, $"{rawPath} → {status}");
    }

    [Theory]
    [InlineData("/js")]
    [InlineData("/js/")]
    [InlineData("/media/")]
    [InlineData("/media/2026")]
    [InlineData("/settings.json")]
    [InlineData("/secrets.dat")]
    [InlineData("/media/secrets.dat")]
    public async Task Keine_Verzeichnisse_und_nichts_ausserhalb_der_Ordner(string path)
    {
        using var client = ContentServerFixture.Client();
        using var request = fixture.Get(path);

        using var response = await client.SendAsync(request, Token);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public void Medienadressen_liegen_auf_dem_eigenen_Ursprung()
    {
        Assert.Equal("/media/", _server.MediaBase);
        Assert.Equal(_server.Origin, new Uri(_server.StartUrl.GetLeftPart(UriPartial.Authority)));
        Assert.Equal("/index.html", _server.StartUrl.AbsolutePath);
    }
}
