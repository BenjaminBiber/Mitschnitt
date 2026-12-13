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
}
