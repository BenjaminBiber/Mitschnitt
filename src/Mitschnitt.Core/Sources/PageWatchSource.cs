using System.Net;
using System.Text.RegularExpressions;
using Mitschnitt.Core.Storage.Repositories;

namespace Mitschnitt.Core.Sources;

/// <summary>
/// Beobachtet eine Seite wie <c>anthropic.com/news</c> (Research R7): neue Links desselben Hosts werden Fundstücke.
/// Der erste Abruf legt nur die Grundlinie fest. Cursor <c>{"seen":[…]}</c> = alle Links der zuletzt gelesenen Seite.
/// Links, die nach Navigation aussehen (<see cref="IsArticleLink"/>), werden gemerkt, aber nie Fundstücke.
/// </summary>
public sealed partial class PageWatchSource : ISource
{
    /// <summary>Mindestzahl Wörter im Linktext eines Artikels; Menüpunkte wie „Milchpreis“ oder „Seite 2“ haben weniger.</summary>
    public const int MinTitleWords = 3;

    // Pfadteile von Übersichts-, Such- und Schlagwortseiten; zählen nur als einer der letzten beiden Pfadteile
    // (/thema/milchkrise, /suche), damit Artikel unter /topics/ki/artikel-x erhalten bleiben.
    private static readonly HashSet<string> NavigationSegments = new(StringComparer.OrdinalIgnoreCase)
    {
        "suche", "search", "tag", "tags", "thema", "themen", "topic", "topics", "kategorie", "kategorien", "category",
        "categories", "rubrik", "schlagwort", "schlagworte", "autor", "autoren", "author", "authors", "seite", "page",
        "login", "anmelden", "registrieren", "abo", "newsletter", "impressum", "datenschutz", "kontakt",
    };

    // Abfrageparameter einer Suche.
    private static readonly HashSet<string> SearchParameters = new(StringComparer.OrdinalIgnoreCase) { "q", "query", "s", "search", "suche", "keyword", "keywords" };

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
                .Where(l => !cursor.Seen.Contains(l.Url, StringComparer.Ordinal) && IsArticleLink(new Uri(l.Url), l.Title))
                .Select(l => DirectFinding.Create(source, l.Url, l.Url, l.Title, string.Empty, null, null, null, now))
                .ToList();

        // Alle Links bleiben gemerkt, sonst kehrten ältere Einträge bei langen Seiten als „neu“ zurück.
        var next = new SeenCursor { Seen = [.. links.Select(l => l.Url)] };
        return new SourceFetchResult(findings, next.ToJson());
    }

    /// <summary>
    /// true, wenn der Link wie ein Artikel aussieht: kein Such-, Schlagwort-, Kategorie- oder Menülink (Pfadteil wie
    /// <c>/thema/</c> oder <c>/suche</c>, Suchparameter wie <c>?query=</c>) und mindestens <see cref="MinTitleWords"/>
    /// Wörter im Linktext.
    /// </summary>
    public static bool IsArticleLink(Uri url, string title)
    {
        ArgumentNullException.ThrowIfNull(url);
        if (url.AbsolutePath.Split('/', StringSplitOptions.RemoveEmptyEntries).TakeLast(2).Any(NavigationSegments.Contains))
        {
            return false;
        }

        var query = url.Query.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries);
        if (query.Any(p => SearchParameters.Contains(p.Split('=', 2)[0])))
        {
            return false;
        }

        return (title ?? string.Empty).Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Length >= MinTitleWords;
    }

    /// <summary>
    /// Links desselben Hosts ohne Fragment, ohne die Seite selbst, in Seitenreihenfolge und ohne Dubletten. Steht derselbe
    /// Link mehrmals da (Bild und Überschrift eines Anrisses), gilt der erste nicht leere Linktext.
    /// </summary>
    public static IReadOnlyList<(string Url, string Title)> ExtractLinks(string html, Uri page)
    {
        var result = new List<(string Url, string Title)>();
        var index = new Dictionary<string, int>(StringComparer.Ordinal);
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
            var title = SourceText.Clean(match.Groups["body"].Value);
            if (seen.Add(normalized))
            {
                index[normalized] = result.Count;
                result.Add((normalized, title.Length > 0 ? title : normalized));
            }
            else if (title.Length > 0 && index.TryGetValue(normalized, out var at) && result[at].Title == normalized)
            {
                result[at] = (normalized, title);
            }
        }

        return result;
    }

    private static string Normalize(Uri url) => new UriBuilder(url) { Fragment = string.Empty }.Uri.AbsoluteUri.TrimEnd('/');

    [GeneratedRegex("""<a\b[^>]*?\bhref\s*=\s*(?:"(?<dq>[^"]*)"|'(?<sq>[^']*)')[^>]*>(?<body>.*?)</a\s*>""", RegexOptions.IgnoreCase | RegexOptions.Singleline)]
    private static partial Regex AnchorRegex();
}
