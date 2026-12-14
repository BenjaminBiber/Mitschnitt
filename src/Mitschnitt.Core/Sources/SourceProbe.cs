using System.Net;
using System.Xml;
using System.Xml.Linq;
using Mitschnitt.Core.Storage.Repositories;

namespace Mitschnitt.Core.Sources;

/// <summary>
/// Erreichbarkeitsprüfung mit dem gemeinsamen <see cref="HttpClient"/> und kurzer Zeitgrenze: Ein Feed muss als RSS oder
/// Atom lesbar sein (<see cref="FeedReader"/>), eine beobachtete Seite muss HTML liefern. Meldungen enthalten die Adresse
/// nicht (private Feeds, <see cref="PrivateFeed"/>).
/// </summary>
public sealed class SourceProbe(HttpClient http, TimeSpan? timeout = null) : ISourceProbe
{
    private readonly HttpClient _http = http ?? throw new ArgumentNullException(nameof(http));
    private readonly TimeSpan _timeout = timeout ?? TimeSpan.FromSeconds(20);

    /// <inheritdoc />
    public async Task<ProbeResult> ProbeAsync(SourceType type, string url, CancellationToken cancellationToken = default)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
        {
            return new ProbeResult(false, "Keine gültige http- oder https-Adresse.");
        }

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(_timeout);
        string body;
        string? mediaType;
        try
        {
            using var response = await _http.GetAsync(uri, timeout.Token).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
            {
                return new ProbeResult(false, StatusMessage(response.StatusCode));
            }

            mediaType = response.Content.Headers.ContentType?.MediaType;
            body = await response.Content.ReadAsStringAsync(timeout.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return new ProbeResult(false, $"Keine Antwort innerhalb von {_timeout.TotalSeconds:0} Sekunden.");
        }
        catch (HttpRequestException)
        {
            return new ProbeResult(false, "Server nicht erreichbar.");
        }

        return type switch
        {
            SourceType.Feed => Feed(body, uri),
            SourceType.PageWatch => Page(body, mediaType),
            _ => new ProbeResult(true, "Erreichbar."),
        };
    }

    private static ProbeResult Feed(string body, Uri uri)
    {
        try
        {
            var settings = new XmlReaderSettings { DtdProcessing = DtdProcessing.Ignore, XmlResolver = null };
            using var reader = XmlReader.Create(new StringReader(body), settings);
            var root = XDocument.Load(reader).Root;
            if (root is null || root.Name.LocalName is not ("rss" or "feed" or "RDF"))
            {
                return new ProbeResult(false, "Kein RSS- oder Atom-Feed.");
            }

            var count = FeedReader.Parse(body, uri).Count;
            return new ProbeResult(true, count == 1 ? "Feed lesbar, 1 Eintrag." : $"Feed lesbar, {count} Einträge.");
        }
        catch (Exception ex) when (ex is XmlException or FormatException)
        {
            return new ProbeResult(false, "Kein lesbarer RSS- oder Atom-Feed.");
        }
    }

    private static ProbeResult Page(string body, string? mediaType)
    {
        var html = mediaType?.Contains("html", StringComparison.OrdinalIgnoreCase) == true
            || body.Contains("<html", StringComparison.OrdinalIgnoreCase);
        return html ? new ProbeResult(true, "Seite erreichbar.") : new ProbeResult(false, "Die Adresse liefert keine HTML-Seite.");
    }

    private static string StatusMessage(HttpStatusCode status) => status switch
    {
        HttpStatusCode.NotFound => "Adresse nicht gefunden (404).",
        HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden => $"Zugriff verweigert ({(int)status}).",
        _ => $"Antwort {(int)status} vom Server.",
    };
}
