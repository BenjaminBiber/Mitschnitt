using System.Net;
using Microsoft.Extensions.Logging.Abstractions;
using Mitschnitt.Content;

namespace Mitschnitt.Host.Tests.Content;

/// <summary>
/// Echter Server mit einem kleinen <c>wwwroot</c>, einem Medienordner und einer geheimen Datei daneben, die nie
/// erreichbar sein darf.
/// </summary>
public sealed class ContentServerFixture : IAsyncLifetime
{
    public ContentServerFixture()
    {
        Root = Path.Combine(Path.GetTempPath(), "mitschnitt-content-tests", Guid.NewGuid().ToString("N"));
        WwwRoot = Path.Combine(Root, "wwwroot");
        Media = Path.Combine(Root, "data", "media");
        Directory.CreateDirectory(Path.Combine(WwwRoot, "js"));
        Directory.CreateDirectory(Path.Combine(WwwRoot, "css"));
        Directory.CreateDirectory(Path.Combine(WwwRoot, "fonts"));
        Directory.CreateDirectory(Path.Combine(WwwRoot, "img"));
        Directory.CreateDirectory(Path.Combine(Media, "2026"));
        File.WriteAllText(Path.Combine(WwwRoot, "index.html"), "<!doctype html><title>Mitschnitt</title>");
        File.WriteAllText(Path.Combine(WwwRoot, "js", "app.js"), "export const a = 1;");
        File.WriteAllText(Path.Combine(WwwRoot, "css", "base.css"), "body{}");
        File.WriteAllBytes(Path.Combine(WwwRoot, "fonts", "Archivo.woff2"), [1, 2, 3, 4]);
        File.WriteAllText(Path.Combine(WwwRoot, "img", "logo.svg"), "<svg xmlns=\"http://www.w3.org/2000/svg\"/>");
        Audio = [.. Enumerable.Range(0, 1000).Select(i => (byte)(i % 251))];
        File.WriteAllBytes(Path.Combine(Media, "2026", "folge 1.mp3"), Audio);
        File.WriteAllText(Path.Combine(Root, "data", "secrets.dat"), "geheim");
        File.WriteAllText(Path.Combine(Root, "data", "settings.json"), "{}");
        Server = new LocalContentServer(WwwRoot, Media, NullLogger<LocalContentServer>.Instance);
    }

    public string Root { get; }

    public string WwwRoot { get; }

    public string Media { get; }

    public byte[] Audio { get; }

    public LocalContentServer Server { get; }

    public async ValueTask InitializeAsync() => await Server.StartAsync(CancellationToken.None);

    public async ValueTask DisposeAsync()
    {
        await Server.DisposeAsync();
        Directory.Delete(Root, recursive: true);
    }

    /// <summary>Client ohne eigene Cookie-Verwaltung und ohne Umleitungen; Kopfzeilen setzt der Test.</summary>
    public static HttpClient Client() =>
        new(new SocketsHttpHandler { UseCookies = false, AllowAutoRedirect = false, UseProxy = false }) { Timeout = TimeSpan.FromSeconds(10) };

    /// <summary>Anfrage mit gültigem Cookie.</summary>
    public HttpRequestMessage Get(string path, HttpMethod? method = null)
    {
        var request = new HttpRequestMessage(method ?? HttpMethod.Get, new Uri(Server.Origin, path));
        request.Headers.Add("Cookie", $"{LocalContentServer.TokenName}={Server.Token}");
        return request;
    }

    /// <summary>Schickt eine Anfrage mit unverändertem Pfad (für <c>..</c> und Kodierungen, die HttpClient sonst glättet).</summary>
    public async Task<HttpStatusCode> RawStatusAsync(string rawPath)
    {
        using var tcp = new System.Net.Sockets.TcpClient();
        await tcp.ConnectAsync(IPAddress.Loopback, Server.Origin.Port);
        await using var stream = tcp.GetStream();
        var text = $"GET {rawPath} HTTP/1.1\r\nHost: 127.0.0.1:{Server.Origin.Port}\r\nCookie: {LocalContentServer.TokenName}={Server.Token}\r\nConnection: close\r\n\r\n";
        await stream.WriteAsync(System.Text.Encoding.ASCII.GetBytes(text));
        using var reader = new StreamReader(stream);
        var statusLine = await reader.ReadLineAsync() ?? "";
        return (HttpStatusCode)int.Parse(statusLine.Split(' ')[1], System.Globalization.CultureInfo.InvariantCulture);
    }
}
