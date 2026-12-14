using Microsoft.Extensions.Time.Testing;
using Mitschnitt.Core.Sources;
using Mitschnitt.Core.Storage.Repositories;

namespace Mitschnitt.Core.Tests.Sources;

public class PageWatchSourceTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 10, 6, 0, 0, TimeSpan.Zero);

    private static Source Page(string? cursor = null) =>
        new() { Id = 11, Type = SourceType.PageWatch, Value = "https://www.example.com/news", Cursor = cursor };

    [Fact]
    public async Task Erster_Abruf_legt_nur_die_Grundlinie_fest()
    {
        var handler = FakeHttpHandler.WithFile("page-before.html");
        var source = new PageWatchSource(handler.Client(), new FakeTimeProvider(Now));

        var result = await source.FetchAsync(Page(), TestContext.Current.CancellationToken);

        Assert.Empty(result.Findings);
        Assert.Equal(
            ["https://www.example.com", "https://www.example.com/news/post-a", "https://www.example.com/news/post-b"],
            SeenCursor.Parse(result.Cursor)!.Seen);
    }

    [Fact]
    public async Task Neuer_Link_desselben_Hosts_wird_Fundstueck()
    {
        var baseline = await new PageWatchSource(FakeHttpHandler.WithFile("page-before.html").Client(), new FakeTimeProvider(Now))
            .FetchAsync(Page(), TestContext.Current.CancellationToken);
        var source = new PageWatchSource(FakeHttpHandler.WithFile("page-after.html").Client(), new FakeTimeProvider(Now));

        var result = await source.FetchAsync(Page(baseline.Cursor), TestContext.Current.CancellationToken);

        var finding = Assert.Single(result.Findings);
        Assert.Equal("https://www.example.com/news/post-c", finding.ExternalId);
        Assert.Equal("https://www.example.com/news/post-c", finding.Url);
        Assert.Equal("Post C & more", finding.Title);
        Assert.Equal(11, finding.SourceId);
        Assert.Equal(FetchPath.Direct, finding.FetchPath);
        Assert.Null(finding.PublishedAt);
        Assert.Contains("https://www.example.com/news/post-c", SeenCursor.Parse(result.Cursor)!.Seen);
    }
    [Theory]
    [InlineData("https://www.proplanta.de/thema/milchkrise", "Milchkrise")]
    [InlineData("https://www.proplanta.de/thema/milchpreisentwicklung", "Entwicklung der Milchpreise im Überblick")]
    [InlineData("https://www.profi.de/suche?query=Wer+hat+mehr+kW&sort=score", "Wer hat mehr kW? Der Fendt 724 Vario")]
    [InlineData("https://www.example.com/tag/landtechnik", "Alles zur Landtechnik hier")]
    [InlineData("https://www.example.com/news/seite/2", "Weitere Meldungen auf Seite 2")]
    [InlineData("https://www.example.com/news/kontakt", "Kontakt")]
    [InlineData("https://www.example.com/news/2026/horsch", "Horsch")]
    public void Navigation_ist_kein_Artikel(string url, string title) => Assert.False(PageWatchSource.IsArticleLink(new Uri(url), title));

    [Theory]
    [InlineData("https://www.topagrar.com/management-und-politik/news/ukrainischer-milchwirtschaft-droht-harter-winter-20032190.html", "Ukrainischer Milchwirtschaft droht harter Winter")]
    [InlineData("https://www.example.com/topics/ki/neues-modell", "Neues Modell schlägt alle Tests")]
    [InlineData("https://www.example.com/news/horsch?utm_source=start", "Horsch zeigt neuen Grubber")]
    public void Artikel_bleiben(string url, string title) => Assert.True(PageWatchSource.IsArticleLink(new Uri(url), title));

    [Fact]
    public void Doppelter_Link_bekommt_den_Text_der_Ueberschrift()
    {
        const string html = """
            <a href="/news/horsch"><img src="horsch.jpg"></a>
            <a href="/news/horsch">Horsch setzt auf 18 Meter Arbeitsbreite</a>
            <a href="/news/horsch">Weiterlesen</a>
            """;

        var link = Assert.Single(PageWatchSource.ExtractLinks(html, new Uri("https://www.example.com/news")));

        Assert.Equal(("https://www.example.com/news/horsch", "Horsch setzt auf 18 Meter Arbeitsbreite"), link);
    }

    [Fact]
    public async Task Navigationslinks_werden_gemerkt_aber_keine_Fundstuecke()
    {
        const string html = """
            <a href="/thema/milchpreis">Milchpreis</a>
            <a href="/news/milchpreis-steigt">Milchpreis steigt im Dezember deutlich</a>
            """;
        var handler = new FakeHttpHandler(_ => FakeHttpHandler.Ok(html));
        var source = new PageWatchSource(handler.Client(), new FakeTimeProvider(Now));
        var cursor = new SeenCursor { Seen = [] }.ToJson();

        var result = await source.FetchAsync(Page(cursor), TestContext.Current.CancellationToken);

        var finding = Assert.Single(result.Findings);
        Assert.Equal("https://www.example.com/news/milchpreis-steigt", finding.Url);
        Assert.Contains("https://www.example.com/thema/milchpreis", SeenCursor.Parse(result.Cursor)!.Seen);
    }
}
