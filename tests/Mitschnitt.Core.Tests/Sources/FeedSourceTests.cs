using System.Net;
using System.Text;
using Microsoft.Extensions.Time.Testing;
using Mitschnitt.Core.Sources;
using Mitschnitt.Core.Storage.Repositories;

namespace Mitschnitt.Core.Tests.Sources;

public class FeedSourceTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 10, 6, 0, 0, TimeSpan.Zero);

    private static Source Feed(string? cursor = null) =>
        new() { Id = 7, Type = SourceType.Feed, Value = "https://blog.example.com/feed", Cursor = cursor };

    [Fact]
    public async Task Erster_Abruf_liefert_alle_RSS_Eintraege_und_merkt_sie()
    {
        var handler = FakeHttpHandler.WithFile("feed-rss.xml");
        var source = new FeedSource(handler.Client(), new FakeTimeProvider(Now));

        var result = await source.FetchAsync(Feed(), TestContext.Current.CancellationToken);

        Assert.Equal(3, result.Findings.Count);
        var second = result.Findings[0];
        Assert.Equal("https://blog.example.com/?p=2", second.ExternalId);
        Assert.Equal("https://blog.example.com/second", second.Url);
        Assert.Equal("Hello world", second.Text);
        Assert.Equal("Carol", second.Author);
        Assert.Equal(new DateTimeOffset(2026, 12, 9, 8, 0, 0, TimeSpan.Zero), second.PublishedAt);
        Assert.Equal(FetchPath.Direct, second.FetchPath);
        Assert.Equal("https://blog.example.com/first", result.Findings[1].Url);
        Assert.Null(result.Findings[2].PublishedAt);
        Assert.Equal("https://blog.example.com/note", result.Findings[2].ExternalId);

        var cursor = SeenCursor.Parse(result.Cursor)!;
        Assert.Equal(new DateTimeOffset(2026, 12, 9, 8, 0, 0, TimeSpan.Zero), cursor.Since);
        Assert.Equal(3, cursor.Seen.Count);
    }

    [Fact]
    public async Task Zweiter_Abruf_mit_Cursor_liefert_nichts_Neues()
    {
        var handler = FakeHttpHandler.WithFile("feed-rss.xml");
        var source = new FeedSource(handler.Client(), new FakeTimeProvider(Now));

        var first = await source.FetchAsync(Feed(), TestContext.Current.CancellationToken);
        var second = await source.FetchAsync(Feed(first.Cursor), TestContext.Current.CancellationToken);

        Assert.Empty(second.Findings);
        Assert.Equal(first.Cursor, second.Cursor);
    }

    [Fact]
    public async Task Ungesehene_Eintraege_aelter_als_since_werden_uebersprungen()
    {
        var handler = FakeHttpHandler.WithFile("feed-rss.xml");
        var source = new FeedSource(handler.Client(), new FakeTimeProvider(Now));
        var cursor = new SeenCursor { Since = new DateTimeOffset(2026, 12, 8, 0, 0, 0, TimeSpan.Zero) }.ToJson();

        var result = await source.FetchAsync(Feed(cursor), TestContext.Current.CancellationToken);

        Assert.Equal(["https://blog.example.com/?p=2", "https://blog.example.com/note"], result.Findings.Select(f => f.ExternalId));
    }

    [Fact]
    public async Task Atom_Feed_wird_gelesen()
    {
        var handler = FakeHttpHandler.WithFile("feed-atom.xml");
        var source = new FeedSource(handler.Client(), new FakeTimeProvider(Now));

        var result = await source.FetchAsync(Feed(), TestContext.Current.CancellationToken);

        var entry = Assert.Single(result.Findings);
        Assert.Equal("urn:example:entry:1", entry.ExternalId);
        Assert.Equal("https://atom.example.com/entry-1", entry.Url);
        Assert.Equal("Short summary", entry.Text);
        Assert.Equal("Dave", entry.Author);
        Assert.Equal(new DateTimeOffset(2026, 12, 8, 9, 30, 0, TimeSpan.Zero), entry.PublishedAt);
    }

    [Fact]
    public void Seen_ist_auf_200_Kennungen_begrenzt()
    {
        var old = new SeenCursor { Seen = [.. Enumerable.Range(0, 250).Select(i => $"old{i}")] };
        var entries = new[] { new FeedEntry("new", "https://x.example/new", "t", "", null, null) };

        var (fresh, cursor) = FeedReader.SelectNew(entries, old);

        Assert.Single(fresh);
        Assert.Equal(SeenCursor.MaxSeen, cursor.Seen.Count);
        Assert.Equal("new", cursor.Seen[0]);
    }
    [Fact]
    public async Task Latin1_Feed_mit_kaputtem_Content_Type_behaelt_die_Umlaute()
    {
        // Wie proplanta.de: ISO-8859-1 laut XML-Deklaration, im Header unlesbar „charset: iso-8859-1“.
        const string xml = """
            <?xml version="1.0" encoding="ISO-8859-1" ?>
            <rss version="2.0"><channel><title>Agrar</title>
              <item><guid>g1</guid><link>https://agrar.example.com/1</link>
                <title>Geflügelpest in der Südpfalz</title><description>Größere Bestände betroffen</description></item>
            </channel></rss>
            """;
        var handler = new FakeHttpHandler(_ =>
        {
            var content = new ByteArrayContent(Encoding.Latin1.GetBytes(xml));
            content.Headers.TryAddWithoutValidation("Content-Type", "application/rss+xml; charset: iso-8859-1");
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = content };
        });
        var source = new FeedSource(handler.Client(), new FakeTimeProvider(Now));

        var result = await source.FetchAsync(Feed(), TestContext.Current.CancellationToken);

        var finding = Assert.Single(result.Findings);
        Assert.Equal("Geflügelpest in der Südpfalz", finding.Title);
        Assert.Equal("Größere Bestände betroffen", finding.Text);
    }
}
