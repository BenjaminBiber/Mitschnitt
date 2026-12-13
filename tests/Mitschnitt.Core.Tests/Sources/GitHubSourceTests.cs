using System.Net;
using Microsoft.Extensions.Time.Testing;
using Mitschnitt.Core.Sources;
using Mitschnitt.Core.Storage.Repositories;

namespace Mitschnitt.Core.Tests.Sources;

public class GitHubSourceTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 10, 6, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task Liefert_Repositories_mit_Sternen_und_schreibt_Cursor_fort()
    {
        var handler = FakeHttpHandler.WithFile("github-search.json");
        var source = new GitHubSource(handler.Client(), new FakeTimeProvider(Now));

        var result = await source.FetchAsync(
            new Source { Id = 5, Type = SourceType.GithubSearch, Value = "agent" }, TestContext.Current.CancellationToken);

        Assert.Equal(2, result.Findings.Count);
        var first = result.Findings[0];
        Assert.Equal("acme/agent-kit", first.ExternalId);
        Assert.Equal("https://github.com/acme/agent-kit", first.Url);
        Assert.Equal("Toolkit for building coding agents", first.Text);
        Assert.Equal("acme", first.Author);
        Assert.Equal(1234, first.Engagement);
        Assert.Equal(FetchPath.Direct, first.FetchPath);
        Assert.Equal(new DateTimeOffset(2026, 12, 5, 8, 0, 0, TimeSpan.Zero), first.PublishedAt);
        Assert.Equal(string.Empty, result.Findings[1].Text);
        Assert.Equal("""{"since":"2026-12-10"}""", result.Cursor);

        var request = handler.Requests[0];
        Assert.Null(request.Headers.Authorization);
        Assert.NotEmpty(request.Headers.UserAgent);
        var query = Uri.UnescapeDataString(request.RequestUri!.Query);
        Assert.Contains("q=agent created:>2026-12-03", query);
        Assert.Contains("sort=stars", query);
        Assert.Contains("per_page=30", query);
    }

    [Fact]
    public async Task Cursor_und_Token_gehen_in_die_Anfrage()
    {
        var handler = FakeHttpHandler.WithFile("github-search.json");
        var source = new GitHubSource(handler.Client(), new FakeTimeProvider(Now), _ => Task.FromResult<string?>("secret"));

        await source.FetchAsync(
            new Source { Type = SourceType.GithubSearch, Value = "mcp", Cursor = """{"since":"2026-12-06"}""" },
            TestContext.Current.CancellationToken);

        var request = handler.Requests[0];
        Assert.Equal("Bearer", request.Headers.Authorization!.Scheme);
        Assert.Equal("secret", request.Headers.Authorization.Parameter);
        Assert.Contains("created:>2026-12-06", Uri.UnescapeDataString(request.RequestUri!.Query));
    }

    [Fact]
    public async Task Fehlerstatus_wird_als_Ausnahme_gemeldet()
    {
        var handler = new FakeHttpHandler(_ => new HttpResponseMessage(HttpStatusCode.Forbidden));
        var source = new GitHubSource(handler.Client(), new FakeTimeProvider(Now));

        await Assert.ThrowsAsync<HttpRequestException>(() =>
            source.FetchAsync(new Source { Type = SourceType.GithubSearch, Value = "x" }, TestContext.Current.CancellationToken));
    }
}
