using System.Globalization;
using System.Xml;
using System.Xml.Linq;

namespace Mitschnitt.Core.Sources;

/// <summary>Liest RSS 2.0 und Atom und wählt neue Einträge anhand eines <see cref="SeenCursor"/>.</summary>
public static class FeedReader
{
    private static readonly XNamespace Atom = "http://www.w3.org/2005/Atom";
    private static readonly XNamespace Media = "http://search.yahoo.com/mrss/";
    private static readonly XNamespace Dc = "http://purl.org/dc/elements/1.1/";
    private static readonly XNamespace Content = "http://purl.org/rss/1.0/modules/content/";
    private static readonly XNamespace YouTube = "http://www.youtube.com/xml/schemas/2015";

    private static readonly XmlReaderSettings ReaderSettings = new() { DtdProcessing = DtdProcessing.Ignore, XmlResolver = null };

    /// <summary>Liest alle Einträge mit Kennung und Adresse; <paramref name="baseUrl"/> löst relative Links auf.</summary>
    public static IReadOnlyList<FeedEntry> Parse(string xml, Uri baseUrl)
    {
        using var reader = XmlReader.Create(new StringReader(xml), ReaderSettings);
        return Parse(reader, baseUrl);
    }

    /// <summary>
    /// Liest einen Feed aus den rohen Bytes der Antwort. Den Zeichensatz bestimmen Byte-Order-Mark und XML-Deklaration
    /// (ohne beides UTF-8), nicht der <c>Content-Type</c>: manche Server schreiben dort einen falschen oder unlesbaren
    /// Zeichensatz (etwa <c>charset: iso-8859-1</c>), und eine Zeichenkette würde ihn dann schon falsch dekodiert enthalten.
    /// </summary>
    public static IReadOnlyList<FeedEntry> Parse(byte[] xml, Uri baseUrl)
    {
        ArgumentNullException.ThrowIfNull(xml);
        using var reader = XmlReader.Create(new MemoryStream(xml, writable: false), ReaderSettings);
        return Parse(reader, baseUrl);
    }

    private static IReadOnlyList<FeedEntry> Parse(XmlReader reader, Uri baseUrl)
    {
        var root = XDocument.Load(reader).Root ?? throw new FormatException("Feed ohne Wurzelelement.");

        var entries = root.Name == Atom + "feed"
            ? root.Elements(Atom + "entry").Select(e => ParseAtom(e, baseUrl))
            : root.Descendants("item").Select(e => ParseRss(e, baseUrl));
        return [.. entries.OfType<FeedEntry>()];
    }

    /// <summary>
    /// Wählt Einträge, die weder gesehen noch älter als <see cref="SeenCursor.Since"/> sind, und schreibt den Cursor fort
    /// (jüngstes Datum, höchstens <see cref="SeenCursor.MaxSeen"/> Kennungen, neueste zuerst).
    /// </summary>
    public static (IReadOnlyList<FeedEntry> Fresh, SeenCursor Cursor) SelectNew(IReadOnlyList<FeedEntry> entries, SeenCursor? cursor)
    {
        var seen = new HashSet<string>(cursor?.Seen ?? [], StringComparer.Ordinal);
        var since = cursor?.Since;
        var fresh = entries
            .Where(e => !seen.Contains(e.Id) && (since is null || e.Published is null || e.Published > since))
            .ToList();

        var newest = entries.Select(e => e.Published).Append(since).Max();
        var ids = entries.Select(e => e.Id).Concat(cursor?.Seen ?? []).Distinct(StringComparer.Ordinal).Take(SeenCursor.MaxSeen);
        return (fresh, new SeenCursor { Since = newest, Seen = [.. ids] });
    }

    private static FeedEntry? ParseAtom(XElement entry, Uri baseUrl)
    {
        var link = entry.Elements(Atom + "link")
            .FirstOrDefault(l => (string?)l.Attribute("rel") is null or "alternate")?.Attribute("href")?.Value;
        var url = Absolute(link, baseUrl);
        var id = Value(entry.Element(YouTube + "videoId")) ?? Value(entry.Element(Atom + "id")) ?? url;
        if (url is null || id is null)
        {
            return null;
        }

        var text = Value(entry.Element(Atom + "summary")) ?? Value(entry.Element(Atom + "content"))
            ?? Value(entry.Element(Media + "group")?.Element(Media + "description"));
        return new FeedEntry(
            id,
            url,
            SourceText.Clean(Value(entry.Element(Atom + "title"))),
            SourceText.Clean(text),
            Value(entry.Element(Atom + "author")?.Element(Atom + "name")),
            Date(entry.Element(Atom + "published")) ?? Date(entry.Element(Atom + "updated")));
    }

    private static FeedEntry? ParseRss(XElement item, Uri baseUrl)
    {
        var url = Absolute(Value(item.Element("link")), baseUrl);
        var id = Value(item.Element("guid")) ?? url;
        if (url is null || id is null)
        {
            return null;
        }

        var text = Value(item.Element("description")) ?? Value(item.Element(Content + "encoded"));
        return new FeedEntry(
            id,
            url,
            SourceText.Clean(Value(item.Element("title"))),
            SourceText.Clean(text),
            Value(item.Element(Dc + "creator")) ?? Value(item.Element("author")),
            Date(item.Element("pubDate")) ?? Date(item.Element(Dc + "date")));
    }

    private static string? Value(XElement? element) =>
        string.IsNullOrWhiteSpace(element?.Value) ? null : element.Value.Trim();

    private static DateTimeOffset? Date(XElement? element)
    {
        var raw = Value(element);
        if (raw is null)
        {
            return null;
        }

        // RFC 822 mit Zonenkürzel „GMT“/„UT“ kennt TryParse; andere Kürzel bleiben ohne Datum.
        if (raw.EndsWith(" UT", StringComparison.Ordinal))
        {
            raw = raw[..^3] + " GMT";
        }

        return DateTimeOffset.TryParse(raw, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var date)
            ? date.ToUniversalTime()
            : null;
    }

    private static string? Absolute(string? link, Uri baseUrl) =>
        link is not null && Uri.TryCreate(baseUrl, link, out var url) && url.Scheme is "http" or "https"
            ? url.AbsoluteUri
            : null;
}
