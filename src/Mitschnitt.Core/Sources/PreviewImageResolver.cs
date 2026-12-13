using System.Net;
using System.Text;
using System.Text.RegularExpressions;

namespace Mitschnitt.Core.Sources;

/// <summary>
/// Liest <c>og:image</c> bzw. <c>twitter:image</c> aus dem HTML-Kopf einer Seite (Research R7).
/// Gespeichert wird nur die URL; das Bild lädt die Oberfläche direkt von der Quelle.
/// </summary>
public sealed partial class PreviewImageResolver : IPreviewImageResolver
{
    /// <summary>Höchstens so viele Bytes der Seite werden gelesen; der Kopf steht am Anfang.</summary>
    public const int MaxHeadBytes = 256 * 1024;

    // Reihenfolge = Vorrang: Open Graph vor Twitter Cards.
    private static readonly string[] ImageKeys =
    [
        "og:image", "og:image:secure_url", "og:image:url", "twitter:image", "twitter:image:src",
    ];

    private readonly HttpClient _http;

    /// <summary>Erzeugt den Resolver mit dem <see cref="HttpClient"/> für den Seitenabruf.</summary>
    public PreviewImageResolver(HttpClient http)
    {
        _http = http;
    }

    /// <inheritdoc />
    public async Task<Uri?> ResolveAsync(Uri pageUrl, CancellationToken cancellationToken = default)
    {
        if (!IsHttp(pageUrl))
        {
            return null;
        }

        try
        {
            using var response = await _http
                .GetAsync(pageUrl, HttpCompletionOption.ResponseHeadersRead, cancellationToken)
                .ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
            {
                return null;
            }

            var finalUrl = response.RequestMessage?.RequestUri ?? pageUrl;
            await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
            var html = await ReadHeadAsync(stream, cancellationToken).ConfigureAwait(false);
            return ExtractFromHtml(html, finalUrl);
        }
        catch (HttpRequestException)
        {
            return null;
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            // Zeitüberschreitung des HttpClient, nicht Abbruch durch den Aufrufer.
            return null;
        }
    }

    /// <summary>
    /// Sucht im HTML die Vorschaubild-URL und löst relative Angaben gegen <paramref name="baseUrl"/> auf.
    /// Liefert <c>null</c> bei fehlender, leerer oder nicht-http(s)-Angabe.
    /// </summary>
    public static Uri? ExtractFromHtml(string html, Uri baseUrl)
    {
        var head = CutHead(html);
        head = CommentRegex().Replace(head, string.Empty);

        var found = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (Match tag in MetaTagRegex().Matches(head))
        {
            string? key = null;
            string? content = null;
            foreach (Match attr in AttributeRegex().Matches(tag.Value))
            {
                var name = attr.Groups["name"].Value;
                var value = attr.Groups["dq"].Success ? attr.Groups["dq"].Value
                    : attr.Groups["sq"].Success ? attr.Groups["sq"].Value
                    : attr.Groups["bare"].Value;
                if (name.Equals("property", StringComparison.OrdinalIgnoreCase)
                    || name.Equals("name", StringComparison.OrdinalIgnoreCase))
                {
                    key ??= WebUtility.HtmlDecode(value).Trim();
                }
                else if (name.Equals("content", StringComparison.OrdinalIgnoreCase))
                {
                    content ??= WebUtility.HtmlDecode(value).Trim();
                }
            }

            if (key is not null && !string.IsNullOrEmpty(content))
            {
                found.TryAdd(key, content);
            }
        }

        foreach (var wanted in ImageKeys)
        {
            if (found.TryGetValue(wanted, out var raw) && ToAbsoluteHttp(raw, baseUrl) is { } url)
            {
                return url;
            }
        }

        return null;
    }

    private static Uri? ToAbsoluteHttp(string raw, Uri baseUrl)
    {
        if (!Uri.TryCreate(baseUrl, raw, out var url) || !IsHttp(url))
        {
            return null;
        }

        return url;
    }

    private static bool IsHttp(Uri url) =>
        url.IsAbsoluteUri && (url.Scheme == Uri.UriSchemeHttp || url.Scheme == Uri.UriSchemeHttps);

    private static string CutHead(string html)
    {
        var end = html.IndexOf("</head", StringComparison.OrdinalIgnoreCase);
        return end >= 0 ? html[..end] : html;
    }

    private static async Task<string> ReadHeadAsync(Stream stream, CancellationToken cancellationToken)
    {
        var buffer = new byte[MaxHeadBytes];
        var total = 0;
        while (total < buffer.Length)
        {
            var read = await stream.ReadAsync(buffer.AsMemory(total), cancellationToken).ConfigureAwait(false);
            if (read == 0)
            {
                break;
            }

            total += read;
        }

        return Encoding.UTF8.GetString(buffer, 0, total);
    }

    [GeneratedRegex(@"<!--.*?-->", RegexOptions.Singleline)]
    private static partial Regex CommentRegex();

    [GeneratedRegex(@"<meta\b[^>]*>", RegexOptions.IgnoreCase)]
    private static partial Regex MetaTagRegex();

    [GeneratedRegex("""(?<name>[^\s=/"'<>]+)\s*=\s*(?:"(?<dq>[^"]*)"|'(?<sq>[^']*)'|(?<bare>[^\s"'>]+))""")]
    private static partial Regex AttributeRegex();
}
