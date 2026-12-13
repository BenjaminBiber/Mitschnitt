using System.Net;
using Mitschnitt.Core.Settings;
using Mitschnitt.Core.Sources;
using Mitschnitt.Core.Storage.Repositories;
using Mitschnitt.Core.Tests.Storage;
using Mitschnitt.Core.Usage;

namespace Mitschnitt.Core.Tests.Sources;

public sealed class XApiSourceTests : TempDatabase
{
    private const string Timeline = """
        {"data":[
          {"id":"200","text":"Neues Tool https://t.co/abc und https://t.co/zzz","author_id":"42","created_at":"2026-03-09T10:00:00.000Z",
           "public_metrics":{"like_count":10,"retweet_count":5},
           "entities":{"urls":[{"url":"https://t.co/abc","expanded_url":"https://example.com/tool"}]}},
          {"id":"199","text":"Zweiter Post","author_id":"42","created_at":"2026-03-08T10:00:00.000Z"}
        ],
        "includes":{"users":[{"id":"42","username":"AnthropicAI"}]},
        "meta":{"newest_id":"200","result_count":2}}
        """;

    private readonly SourceTestTime _time = new(new DateTimeOffset(2026, 3, 10, 12, 0, 0, TimeSpan.Zero));
    private readonly MemorySecretStore _secrets = new();
    private readonly UsageLedger _ledger;

    public XApiSourceTests()
    {
        _secrets.Set(XApiSource.SecretService, "bearer-1");
        _ledger = new UsageLedger(new UsageLedgerRepository(Database), new ClaudeCallRepository(Database),
            new LimitPolicy(new LimitSettings { XUsdPerMonth = 5 }), _time);
    }

    private static Source Account(string? cursor = null) =>
        new() { Id = 7, Type = SourceType.XAccount, Value = "AnthropicAI", Cursor = cursor };

    private XApiSource Create(FakeHttpHandler handler, XApiSettings? settings = null) =>
        new(new HttpClient(handler), _secrets, _ledger, settings ?? new XApiSettings(), _time);

    private static HttpResponseMessage Default(HttpRequestMessage request)
    {
        var url = request.RequestUri!.ToString();
        if (url.Contains("/users/by/username/", StringComparison.Ordinal))
            return FakeHttpHandler.Json("""{"data":{"id":"42","username":"AnthropicAI"}}""");
        if (url.StartsWith("https://t.co/zzz", StringComparison.Ordinal))
            return new HttpResponseMessage(HttpStatusCode.MovedPermanently) { Headers = { Location = new Uri("https://example.org/ziel") } };
        return FakeHttpHandler.Json(Timeline);
    }

    [Fact]
    public async Task Account_Nutzerabfrage_Posts_und_Cursor()
    {
        var handler = new FakeHttpHandler(Default);
        var result = await Create(handler).FetchAsync(Account(), TestContext.Current.CancellationToken);

        Assert.Null(result.Notice);
        Assert.Equal(2, result.Findings.Count);
        var first = result.Findings[0];
        Assert.Equal("200", first.ExternalId);
        Assert.Equal("https://x.com/AnthropicAI/status/200", first.Url);
        Assert.Equal(FetchPath.XApi, first.FetchPath);
        Assert.Equal(15, first.Engagement);
        Assert.Equal(7, first.SourceId);
        Assert.Equal("""{"userId":"42","sinceId":"200"}""", result.Cursor);

        var timeline = handler.Requests.Single(r => r.RequestUri!.AbsolutePath == "/2/users/42/tweets");
        Assert.Equal("Bearer", timeline.Headers.Authorization!.Scheme);
        Assert.Contains("max_results=50", timeline.RequestUri!.Query, StringComparison.Ordinal);
        Assert.DoesNotContain("since_id", timeline.RequestUri!.Query, StringComparison.Ordinal);

        // 0,010 $ Nutzerabfrage + 2 Posts × 0,005 $ gebucht, Vormerkung von 50 Posts freigegeben.
        Assert.Equal(0.02, _ledger.Used(UsageService.XApi), 6);
    }

    [Fact]
    public async Task SinceId_aus_dem_Cursor_ohne_neue_Nutzerabfrage()
    {
        var handler = new FakeHttpHandler(Default);
        await Create(handler).FetchAsync(Account("""{"userId":"42","sinceId":"150"}"""), TestContext.Current.CancellationToken);

        Assert.DoesNotContain(handler.Requests, r => r.RequestUri!.AbsolutePath.Contains("/users/by/", StringComparison.Ordinal));
        var timeline = handler.Requests.Single(r => r.RequestUri!.AbsolutePath == "/2/users/42/tweets");
        Assert.Contains("since_id=150", timeline.RequestUri!.Query, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Tco_Links_werden_aufgeloest()
    {
        var result = await Create(new FakeHttpHandler(Default)).FetchAsync(Account("""{"userId":"42"}"""), TestContext.Current.CancellationToken);

        Assert.Equal("Neues Tool https://example.com/tool und https://example.org/ziel", result.Findings[0].Text);
    }

    [Fact]
    public async Task Suche_nutzt_recent_search_mit_Mindestmenge()
    {
        var handler = new FakeHttpHandler(Default);
        var source = new Source { Id = 3, Type = SourceType.XSearch, Value = "\"built with claude\"" };
        var result = await Create(handler, new XApiSettings { MaxPostsPerSource = 5 }).FetchAsync(source, TestContext.Current.CancellationToken);

        var request = Assert.Single(handler.Requests, r => r.RequestUri!.Host == "api.x.com");
        Assert.Equal("/2/tweets/search/recent", request.RequestUri!.AbsolutePath);
        Assert.Contains("max_results=10", request.RequestUri.Query, StringComparison.Ordinal);
        Assert.Equal("""{"sinceId":"200"}""", result.Cursor);
    }

    [Fact]
    public async Task Reicht_das_Monatslimit_nicht_entfaellt_der_Abruf()
    {
        _ledger.Book(_ledger.Reserve(UsageService.XApi, 4.9)!, 4.9);
        var handler = new FakeHttpHandler(Default);

        var result = await Create(handler).FetchAsync(Account("""{"userId":"42"}"""), TestContext.Current.CancellationToken);

        Assert.Empty(handler.Requests);
        Assert.Empty(result.Findings);
        Assert.Contains("Monatslimit", result.Notice, StringComparison.Ordinal);
        Assert.Equal("""{"userId":"42"}""", result.Cursor);
    }

    [Fact]
    public async Task Http_402_sperrt_die_X_API_fuer_den_Monat()
    {
        var handler = new FakeHttpHandler(_ => FakeHttpHandler.Json("{}", HttpStatusCode.PaymentRequired));
        var source = Create(handler);

        var result = await source.FetchAsync(Account("""{"userId":"42"}"""), TestContext.Current.CancellationToken);

        Assert.Contains("402", result.Notice, StringComparison.Ordinal);
        Assert.Equal(5, _ledger.Used(UsageService.XApi), 6);
        Assert.False(_ledger.CanSpend(UsageService.XApi, XApiSource.CostPerPost));

        var again = await source.FetchAsync(Account("""{"userId":"42"}"""), TestContext.Current.CancellationToken);
        Assert.Single(handler.Requests);
        Assert.Contains("Monatslimit", again.Notice, StringComparison.Ordinal);

        _time.Now = new DateTimeOffset(2026, 4, 1, 12, 0, 0, TimeSpan.Zero);
        Assert.True(_ledger.CanSpend(UsageService.XApi, XApiSource.CostPerPost));
    }

    [Fact]
    public async Task Http_402_bei_der_Nutzerabfrage_sperrt_ebenfalls()
    {
        var handler = new FakeHttpHandler(_ => FakeHttpHandler.Json("{}", HttpStatusCode.PaymentRequired));

        var result = await Create(handler).FetchAsync(Account(), TestContext.Current.CancellationToken);

        Assert.Contains("402", result.Notice, StringComparison.Ordinal);
        Assert.Equal(5, _ledger.Used(UsageService.XApi), 6);
    }

    [Fact]
    public async Task Hoechstmenge_je_Lauf_begrenzt_weitere_Quellen()
    {
        var handler = new FakeHttpHandler(Default);
        var source = Create(handler, new XApiSettings { MaxPostsPerSource = 50, MaxPostsPerRun = 52 });

        await source.FetchAsync(Account("""{"userId":"42"}"""), TestContext.Current.CancellationToken);
        var second = await source.FetchAsync(Account("""{"userId":"42"}"""), TestContext.Current.CancellationToken);
        Assert.Contains("max_results=50", handler.Requests.Last(r => r.RequestUri!.Host == "api.x.com").RequestUri!.Query, StringComparison.Ordinal);
        Assert.Null(second.Notice);

        // 4 Posts gelesen, 48 bleiben – höchstens so viele, aber mindestens 5 je Abruf.
        await source.FetchAsync(Account("""{"userId":"42"}"""), TestContext.Current.CancellationToken);
        Assert.Contains("max_results=48", handler.Requests.Last(r => r.RequestUri!.Host == "api.x.com").RequestUri!.Query,
            StringComparison.Ordinal);
    }

    [Fact]
    public async Task Ohne_Token_kein_Abruf()
    {
        _secrets.Clear(XApiSource.SecretService);
        var handler = new FakeHttpHandler(Default);
        var source = Create(handler);

        Assert.False(source.IsConfigured);
        var result = await source.FetchAsync(Account(), TestContext.Current.CancellationToken);
        Assert.Empty(handler.Requests);
        Assert.NotNull(result.Notice);
    }
}
