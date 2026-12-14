using System.Net;

namespace Mitschnitt.Core.Sources;

/// <summary>
/// Der gemeinsame <see cref="HttpClient"/> des Laufs: Quellen, Vorschaubilder und Telegram.
/// Er fordert gzip, Deflate und Brotli an: Manche Server (etwa praxis-agrar.de) brechen die unkomprimierte Antwort
/// vor der angekündigten Länge ab, was .NET als „Error while copying content to a stream.“ meldet.
/// </summary>
public static class SourceHttp
{
    /// <summary>Handler mit automatischer Dekomprimierung aller Verfahren.</summary>
    public static SocketsHttpHandler CreateHandler() => new() { AutomaticDecompression = DecompressionMethods.All };

    /// <summary>Erzeugt den Client mit Zeitlimit und User-Agent.</summary>
    public static HttpClient Create(TimeSpan timeout, string userAgent)
    {
        var http = new HttpClient(CreateHandler()) { Timeout = timeout };
        http.DefaultRequestHeaders.UserAgent.ParseAdd(userAgent);
        return http;
    }
}
