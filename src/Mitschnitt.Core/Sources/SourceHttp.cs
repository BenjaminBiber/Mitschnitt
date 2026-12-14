using System.Net;
using System.Net.Sockets;

namespace Mitschnitt.Core.Sources;

/// <summary>
/// Der gemeinsame <see cref="HttpClient"/> des Laufs: Quellen, Vorschaubilder und Telegram.
/// Er fordert gzip, Deflate und Brotli an, weil manche Server (etwa praxis-agrar.de) die unkomprimierte Antwort vor
/// der angekündigten Länge abbrechen („Error while copying content to a stream.“). Verbindungen baut er gestaffelt über
/// alle Adressen auf (<see cref="StaggeredConnect"/>), damit eine tote IPv6-Adresse nicht bis zum Zeitlimit blockiert.
/// </summary>
public static class SourceHttp
{
    /// <summary>Abstand, nach dem die nächste Adresse versucht wird (RFC 8305 empfiehlt 250 ms).</summary>
    public static readonly TimeSpan ConnectStagger = TimeSpan.FromMilliseconds(250);

    /// <summary>Handler mit automatischer Dekomprimierung und gestaffeltem Verbindungsaufbau.</summary>
    public static SocketsHttpHandler CreateHandler() => new()
    {
        AutomaticDecompression = DecompressionMethods.All,
        ConnectCallback = ConnectAsync,
    };

    /// <summary>Erzeugt den Client mit Zeitlimit und User-Agent.</summary>
    public static HttpClient Create(TimeSpan timeout, string userAgent)
    {
        var http = new HttpClient(CreateHandler()) { Timeout = timeout };
        http.DefaultRequestHeaders.UserAgent.ParseAdd(userAgent);
        return http;
    }

    private static async ValueTask<Stream> ConnectAsync(SocketsHttpConnectionContext context, CancellationToken cancellationToken)
    {
        var endPoint = context.DnsEndPoint;
        IReadOnlyList<IPAddress> addresses = IPAddress.TryParse(endPoint.Host, out var literal)
            ? [literal]
            : await Dns.GetHostAddressesAsync(endPoint.Host, cancellationToken).ConfigureAwait(false);

        var socket = await StaggeredConnect.RaceAsync(
            StaggeredConnect.Interleave(addresses),
            (address, token) => ConnectSocketAsync(address, endPoint.Port, token),
            ConnectStagger,
            TimeProvider.System,
            cancellationToken).ConfigureAwait(false);
        return new NetworkStream(socket, ownsSocket: true);
    }

    private static async Task<Socket> ConnectSocketAsync(IPAddress address, int port, CancellationToken cancellationToken)
    {
        var socket = new Socket(address.AddressFamily, SocketType.Stream, ProtocolType.Tcp) { NoDelay = true };
        try
        {
            await socket.ConnectAsync(address, port, cancellationToken).ConfigureAwait(false);
            return socket;
        }
        catch
        {
            socket.Dispose();
            throw;
        }
    }
}
