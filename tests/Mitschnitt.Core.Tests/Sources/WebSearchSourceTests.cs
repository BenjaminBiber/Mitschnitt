using Mitschnitt.Core.Claude;
using Mitschnitt.Core.Prompts;
using Mitschnitt.Core.Sources;
using Mitschnitt.Core.Storage.Repositories;
using Mitschnitt.Core.Tests.Fakes;

namespace Mitschnitt.Core.Tests.Sources;

public sealed class WebSearchSourceTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 10, 12, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset Since = Now.AddDays(-7);

    private static Source Reddit() => new() { Id = 7, Type = SourceType.Reddit, Value = "r/ClaudeAI" };

    private static Source XAccount() => new() { Id = 8, Type = SourceType.XAccount, Value = "@AnthropicAI" };

    private static Task<WebSearchResult> Collect(FakeClaudeRunner runner, Source source) =>
        new WebSearchSource(runner, new PromptLibrary()).CollectAsync(source, Since, Now, 42, "C:\\work", CancellationToken.None);

    [Fact]
    public async Task Reddit_KeepsOnlyMatchingHostsAndDatesInWindow()
    {
        var runner = new FakeClaudeRunner().Enqueue(FakeClaudeRunner.Ok("""
            { "findings": [
              { "url": "https://www.reddit.com/r/ClaudeAI/comments/a1/post", "title": "Fresh", "text": "t", "publishedAt": "2026-12-09T08:00:00Z", "author": "u1", "engagement": 120 },
              { "url": "https://old.reddit.com/r/ClaudeAI/comments/a2", "title": "Subdomain", "text": "t", "publishedAt": "2026-12-05" },
              { "url": "https://news.example.com/reddit.com/story", "title": "Secondary", "text": "t", "publishedAt": "2026-12-09T08:00:00Z" },
              { "url": "https://notreddit.com/r/x", "title": "Lookalike", "text": "t", "publishedAt": "2026-12-09T08:00:00Z" },
              { "url": "https://www.reddit.com/r/ClaudeAI/comments/a3", "title": "Old", "text": "t", "publishedAt": "2026-11-01T08:00:00Z" },
              { "url": "https://www.reddit.com/r/ClaudeAI/comments/a4", "title": "Future", "text": "t", "publishedAt": "2026-12-11T08:00:00Z" },
              { "url": "https://www.reddit.com/r/ClaudeAI/comments/a5", "title": "Undated", "text": "t" },
              { "url": "https://x.com/someone/status/1", "title": "Wrong platform", "text": "t", "publishedAt": "2026-12-09T08:00:00Z" }
            ] }
            """));

        var result = await Collect(runner, Reddit());

        Assert.False(result.Failed);
        Assert.Equal(["Fresh", "Subdomain"], result.Findings.Select(f => f.Title));
        var first = result.Findings[0];
        Assert.Equal(FetchPath.WebSearch, first.FetchPath);
        Assert.Equal(7, first.SourceId);
        Assert.Equal(first.Url, first.ExternalId);
        Assert.Equal("u1", first.Author);
        Assert.Equal(120, first.Engagement);
        Assert.Equal(Now, first.FirstSeenAt);
    }

    [Fact]
    public async Task X_AcceptsXAndTwitterHosts()
    {
        var runner = new FakeClaudeRunner().Enqueue(FakeClaudeRunner.Ok("""
            { "findings": [
              { "url": "https://x.com/AnthropicAI/status/1", "title": "A", "text": "t", "publishedAt": "2026-12-09T08:00:00Z" },
              { "url": "https://twitter.com/AnthropicAI/status/2", "title": "B", "text": "t", "publishedAt": "2026-12-08T08:00:00Z" },
              { "url": "https://x.com/AnthropicAI/status/1", "title": "Duplicate", "text": "t", "publishedAt": "2026-12-09T08:00:00Z" },
              { "url": "https://www.reddit.com/r/ClaudeAI/comments/a1", "title": "C", "text": "t", "publishedAt": "2026-12-09T08:00:00Z" }
            ] }
            """));

        var result = await Collect(runner, XAccount());

        Assert.Equal(["A", "B"], result.Findings.Select(f => f.Title));
        Assert.All(result.Findings, f => Assert.Equal(FetchPath.WebSearch, f.FetchPath));
    }

    [Fact]
    public async Task OneCallPerSource_WithWebToolsSchemaAndQuotedValue()
    {
        var runner = new FakeClaudeRunner().Enqueue(FakeClaudeRunner.Ok("""{ "findings": [] }"""));

        await Collect(runner, XAccount());

        var request = Assert.Single(runner.Requests);
        Assert.Equal(WebSearchSource.StepName, request.Step);
        Assert.Equal("source:8", request.ItemKey);
        Assert.Equal(42, request.RunId);
        Assert.Equal("sonnet", request.Model);
        Assert.Equal(ClaudeTools.Web, request.Tools);
        Assert.Contains("\"findings\"", request.JsonSchema, StringComparison.Ordinal);
        Assert.Contains("<quelle id=\"source:8\">\nAnthropicAI\n</quelle>", request.Prompt, StringComparison.Ordinal);
        Assert.Contains("2026-12-03T12:00Z", request.Prompt, StringComparison.Ordinal);
        Assert.Contains("x.com, twitter.com", request.Prompt, StringComparison.Ordinal);
        Assert.DoesNotContain("{{", request.Prompt, StringComparison.Ordinal);
    }

    [Fact]
    public async Task FailedCall_YieldsEmptySource()
    {
        var runner = new FakeClaudeRunner().Enqueue(FakeClaudeRunner.Failure(ClaudeOutcomeKind.Timeout));

        var result = await Collect(runner, Reddit());

        Assert.True(result.Failed);
        Assert.Empty(result.Findings);
    }

    [Fact]
    public async Task LongText_IsTruncatedTo4000Characters()
    {
        var text = new string('a', 5000);
        var runner = new FakeClaudeRunner().Enqueue(FakeClaudeRunner.Ok(
            $$"""{ "findings": [ { "url": "https://reddit.com/r/a/1", "title": "T", "text": "{{text}}", "publishedAt": "2026-12-09T08:00:00Z" } ] }"""));

        var result = await Collect(runner, Reddit());

        Assert.Equal(4000, Assert.Single(result.Findings).Text.Length);
    }

    [Fact]
    public async Task UnsupportedSourceType_Throws()
    {
        var source = new Source { Id = 1, Type = SourceType.Feed, Value = "https://example.com/feed" };

        await Assert.ThrowsAsync<ArgumentException>(() => Collect(new FakeClaudeRunner(), source));
    }

    [Fact]
    public void Schema_IsEmbeddedWithVersion()
    {
        var schema = new PromptLibrary().GetSchema(WebSearchSource.PromptName);

        Assert.Equal(1, schema.Version);
        Assert.Equal(1, new PromptLibrary().GetPrompt(WebSearchSource.PromptName).Version);
    }
}
