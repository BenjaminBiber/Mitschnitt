using System.Text.Json.Nodes;
using Microsoft.Extensions.Time.Testing;
using Mitschnitt.Core.Sources;
using Mitschnitt.Core.Storage.Repositories;

namespace Mitschnitt.Core.Tests.Sources;

public class HackerNewsSourceTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 10, 6, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task Liefert_Stories_als_direkte_Fundstuecke_und_schreibt_Cursor_fort()
    {
        var handler = FakeHttpHandler.WithFile("hn-stories.json");
        var source = new HackerNewsSource(handler.Client(), new FakeTimeProvider(Now));

        var result = await source.FetchAsync(new Source { Id = 3, Type = SourceType.HnStories, Value = "100" }, TestContext.Current.CancellationToken);

        Assert.Equal(2, result.Findings.Count);
        var first = result.Findings[0];
        Assert.Equal("42000002", first.ExternalId);
        Assert.Equal("https://www.anthropic.com/news/claude-code-3", first.Url);
        Assert.Equal(512, first.Engagement);
        Assert.Equal(3, first.SourceId);
        Assert.Equal(FetchPath.Direct, first.FetchPath);
        Assert.Equal(Now, first.FirstSeenAt);
        Assert.Equal(DateTimeOffset.FromUnixTimeSeconds(1796810400), first.PublishedAt);

        var ask = result.Findings[1];
        Assert.Equal("https://news.ycombinator.com/item?id=42000001", ask.Url);
        Assert.Equal("Curious how people & teams use agents.", ask.Text);

        Assert.Equal(1796810400, JsonNode.Parse(result.Cursor!)!["since"]!.GetValue<long>());
        var query = Uri.UnescapeDataString(handler.Requests[0].RequestUri!.Query);
        Assert.Contains("tags=story", query);
        Assert.Contains($"points>100,created_at_i>{(Now - TimeSpan.FromDays(7)).ToUnixTimeSeconds()}", query);
    }

    [Fact]
    public async Task Cursor_begrenzt_Anfrage_und_Treffer()
    {
        var handler = FakeHttpHandler.WithFile("hn-stories.json");
        var source = new HackerNewsSource(handler.Client(), new FakeTimeProvider(Now));

        var result = await source.FetchAsync(
            new Source { Type = SourceType.HnShow, Value = "", Cursor = """{"since":1796724000}""" },
            TestContext.Current.CancellationToken);

        Assert.Equal("42000002", Assert.Single(result.Findings).ExternalId);
        var query = Uri.UnescapeDataString(handler.Requests[0].RequestUri!.Query);
        Assert.Contains("tags=show_hn", query);
        Assert.Contains("points>30,created_at_i>1796724000", query);
    }

    [Fact]
    public async Task Ohne_neue_Treffer_bleibt_der_Cursor_stehen()
    {
        var handler = new FakeHttpHandler(_ => FakeHttpHandler.Ok("""{"hits":[]}"""));
        var source = new HackerNewsSource(handler.Client(), new FakeTimeProvider(Now));

        var result = await source.FetchAsync(
            new Source { Type = SourceType.HnStories, Value = "100", Cursor = """{"since":1796810400}""" },
            TestContext.Current.CancellationToken);

        Assert.Empty(result.Findings);
        Assert.Equal(1796810400, JsonNode.Parse(result.Cursor!)!["since"]!.GetValue<long>());
    }
}
