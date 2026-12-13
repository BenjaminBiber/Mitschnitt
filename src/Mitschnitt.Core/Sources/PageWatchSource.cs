using System.Net;
using System.Text.RegularExpressions;
using Mitschnitt.Core.Storage.Repositories;

namespace Mitschnitt.Core.Sources;

/// <summary>
/// Beobachtet eine Seite wie <c>anthropic.com/news</c> (Research R7): neue Links desselben Hosts werden Fundstücke.
/// Der erste Abruf legt nur die Grundlinie fest. Cursor <c>{"seen":[…]}</c> = alle Links der zuletzt gelesenen Seite.
/// </summary>
public sealed partial class PageWatchSource : ISource
{
    private readonly HttpClient _http;
    private readonly TimeProvider _time;

    /// <summary>Erzeugt die Quelle.</summary>
    public PageWatchSource(HttpClient http, TimeProvider time)
    {
        _http = http;
        _time = time;
    }

    /// <inheritdoc />
    public IReadOnlyCollection<SourceType> Types { get; } = [SourceType.PageWatch];

    /// <inheritdoc />
    public async Task<SourceFetchResult> FetchAsync(Source source, CancellationToken cancellationToken = default)
    {
        var page = new Uri(source.Value);
        var html = await _http.GetStringAsync(page, cancellationToken).ConfigureAwait(false);
        var links = ExtractLinks(html, page);
        var cursor = SeenCursor.Parse(source.Cursor);
        var now = _time.GetUtcNow();

        var findings = cursor is null
            ? []
            : links
                .Where(l => !cursor.Seen.Contains(l.Url, StringComparer.Ordinal))
                .Select(l => DirectFinding.Create(source, l.Url, l.Url, l.Title, string.Empty, null, null, null, now))
                .ToList();

        // Alle Links bleiben gemerkt, sonst kehrten ältere Einträge bei langen Seiten als „neu“ zurück.
        var next = new SeenCursor { Seen = [.. links.Select(l => l.Url)] };
        return new SourceFetchResult(findings, next.ToJson());
    }

    /// <summary>Links desselben Hosts ohne Fragment, ohne die Seite selbst, in Seitenreihenfolge und ohne Dubletten.</summary>
    public static IReadOnlyList<(string Url, string Title)> ExtractLinks(string html, Uri page)
    {
        var result = new List<(string, string)>();
        var seen = new HashSet<string>(StringComparer.Ordinal) { Normalize(page) };
        foreach (Match match in AnchorRegex().Matches(html))
        {
            var href = WebUtility.HtmlDecode(match.Groups["dq"].Success ? match.Groups["dq"].Value : match.Groups["sq"].Value);
            if (!Uri.TryCreate(page, href.Trim(), out var url)
                || url.Scheme is not ("http" or "https")
                || !string.Equals(url.Host, page.Host, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var normalized = Normalize(url);
            if (seen.Add(normalized))
            {
                var title = SourceText.Clean(match.Groups["body"].Value);
                result.Add((normalized, title.Length > 0 ? title : normalized));
            }
        }

        return result;
    }

    private static string Normalize(Uri url) => new UriBuilder(url) { Fragment = string.Empty }.Uri.AbsoluteUri.TrimEnd('/');

    [GeneratedRegex("""<a\b[^>]*?\bhref\s*=\s*(?:"(?<dq>[^"]*)"|'(?<sq>[^']*)')[^>]*>(?<body>.*?)</a\s*>""", RegexOptions.IgnoreCase | RegexOptions.Singleline)]
    private static partial Regex AnchorRegex();
}
