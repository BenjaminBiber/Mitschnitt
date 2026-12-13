using System.Net;
using System.Text;
using Mitschnitt.Core.Sources;
using Mitschnitt.Core.Storage.Repositories;

namespace Mitschnitt.Core.Tests.Sources;

public sealed class RedditApiSourceTests
{
    private const string Listing = """
        {"data":{"children":[
          {"kind":"t3","data":{"id":"angepinnt","title":"Regeln","stickied":true,"permalink":"/r/ClaudeAI/comments/x/"}},
          {"kind":"t3","data":{"id":"abc","title":"Claude Code 2.0","selftext":"Erfahrungen","is_self":true,
            "permalink":"/r/ClaudeAI/comments/abc/claude_code_20/","author":"nutzer1","created_utc":1773100800.0,"score":512}},
          {"kind":"t3","data":{"id":"def","title":"Neues MCP","selftext":"","is_self":false,"url":"https://example.com/mcp",
            "permalink":"/r/ClaudeAI/comments/def/neues_mcp/","author":"nutzer2","created_utc":1773000000,"score":40}}
        ]}}
        """;

    private readonly SourceTestTime _time = new(new DateTimeOffset(2026, 3, 10, 12, 0, 0, TimeSpan.Zero));
    private readonly MemorySecretStore _secrets = new();

    public RedditApiSourceTests()
    {
        _secrets.Set(RedditApiSource.ClientIdService, "id");
        _secrets.Set(RedditApiSource.ClientSecretService, "geheim");
    }

    private static readonly Source Subreddit = new() { Id = 4, Type = SourceType.Reddit, Value = "ClaudeAI" };

    private static HttpResponseMessage Default(HttpRequestMessage request) =>
        request.RequestUri!.Host == "www.reddit.com"
            ? FakeHttpHandler.Json("""{"access_token":"tok-1","token_type":"bearer","expires_in":86400}""")
            : FakeHttpHandler.Json(Listing);

    [Fact]
    public async Task OAuth_client_credentials_und_Top_der_Woche()
    {
        var handler = new FakeHttpHandler(Default);
        var source = new RedditApiSource(new HttpClient(handler), _secrets, _time);

        var result = await source.FetchAsync(Subreddit, TestContext.Current.CancellationToken);

        var token = handler.Requests[0];
        Assert.Equal(HttpMethod.Post, token.Method);
        Assert.Equal("https://www.reddit.com/api/v1/access_token", token.RequestUri!.ToString());
        Assert.Equal("Basic", token.Headers.Authorization!.Scheme);
        Assert.Equal(Convert.ToBase64String(Encoding.UTF8.GetBytes("id:geheim")), token.Headers.Authorization.Parameter);
        Assert.Equal("grant_type=client_credentials", handler.Bodies[0]);

        var listing = handler.Requests[1];
        Assert.Equal("oauth.reddit.com", listing.RequestUri!.Host);
        Assert.Equal("/r/ClaudeAI/top", listing.RequestUri.AbsolutePath);
        Assert.Contains("t=week", listing.RequestUri.Query, StringComparison.Ordinal);
        Assert.Equal("tok-1", listing.Headers.Authorization!.Parameter);
        Assert.NotEmpty(listing.Headers.UserAgent);

        Assert.Equal(2, result.Findings.Count);
        var first = result.Findings[0];
        Assert.Equal("abc", first.ExternalId);
        Assert.Equal("https://www.reddit.com/r/ClaudeAI/comments/abc/claude_code_20/", first.Url);
        Assert.Equal(512, first.Engagement);
        Assert.Equal(FetchPath.RedditApi, first.FetchPath);
        Assert.Equal(DateTimeOffset.FromUnixTimeSeconds(1773100800), first.PublishedAt);
        Assert.StartsWith("https://example.com/mcp", result.Findings[1].Text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Token_wird_wiederverwendet()
    {
        var handler = new FakeHttpHandler(Default);
        var source = new RedditApiSource(new HttpClient(handler), _secrets, _time);

        await source.FetchAsync(Subreddit, TestContext.Current.CancellationToken);
        await source.FetchAsync(Subreddit with { Value = "r/LocalLLaMA" }, TestContext.Current.CancellationToken);

        Assert.Equal(3, handler.Requests.Count);
        Assert.Equal("/r/LocalLLaMA/top", handler.Requests[2].RequestUri!.AbsolutePath);
    }

    [Fact]
    public async Task Ohne_Zugangsdaten_nicht_konfiguriert_und_kein_Abruf()
    {
        _secrets.Clear(RedditApiSource.ClientSecretService);
        var handler = new FakeHttpHandler(Default);
        var source = new RedditApiSource(new HttpClient(handler), _secrets, _time);

        Assert.False(source.IsConfigured);
        var result = await source.FetchAsync(Subreddit, TestContext.Current.CancellationToken);
        Assert.Empty(handler.Requests);
        Assert.Empty(result.Findings);
        Assert.NotNull(result.Notice);
    }

    [Fact]
    public async Task Abgelehnter_Zugang_liefert_Hinweis()
    {
        var handler = new FakeHttpHandler(_ => FakeHttpHandler.Json("{}", HttpStatusCode.Unauthorized));
        var result = await new RedditApiSource(new HttpClient(handler), _secrets, _time).FetchAsync(Subreddit, TestContext.Current.CancellationToken);

        Assert.Empty(result.Findings);
        Assert.NotNull(result.Notice);
    }
}
