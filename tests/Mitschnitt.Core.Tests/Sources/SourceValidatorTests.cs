using Mitschnitt.Core.Bridge;
using Mitschnitt.Core.Sources;
using Mitschnitt.Core.Storage.Repositories;

namespace Mitschnitt.Core.Tests.Sources;

public sealed class SourceValidatorTests
{
    [Theory]
    [InlineData(SourceType.HnStories, " 100 ", "100")]
    [InlineData(SourceType.HnShow, "0", "0")]
    [InlineData(SourceType.GithubSearch, "topic:mcp-server", "topic:mcp-server")]
    [InlineData(SourceType.XSearch, "\"built with claude\"", "\"built with claude\"")]
    [InlineData(SourceType.YoutubeChannel, "UCXZCJLdBC09xxGZ6gcdrc6A", "UCXZCJLdBC09xxGZ6gcdrc6A")]
    [InlineData(SourceType.YoutubeChannel, "https://www.youtube.com/channel/UCXZCJLdBC09xxGZ6gcdrc6A", "UCXZCJLdBC09xxGZ6gcdrc6A")]
    [InlineData(SourceType.Feed, "https://simonwillison.net/atom/everything/", "https://simonwillison.net/atom/everything/")]
    [InlineData(SourceType.PageWatch, "https://www.anthropic.com/news", "https://www.anthropic.com/news")]
    [InlineData(SourceType.Reddit, "r/LocalLLaMA", "LocalLLaMA")]
    [InlineData(SourceType.Reddit, "https://www.reddit.com/r/AI_Agents/", "AI_Agents")]
    [InlineData(SourceType.XAccount, "@AnthropicAI", "AnthropicAI")]
    [InlineData(SourceType.XAccount, "https://x.com/simonw", "simonw")]
    public void Gueltige_Werte_werden_bereinigt(SourceType type, string value, string expected)
    {
        Assert.Equal(expected, SourceValidator.NormalizeValue(type, value));
    }

    [Theory]
    [InlineData(SourceType.HnStories, "viele")]
    [InlineData(SourceType.HnStories, "-5")]
    [InlineData(SourceType.HnShow, "100001")]
    [InlineData(SourceType.YoutubeChannel, "@kanal")]
    [InlineData(SourceType.Feed, "simonwillison.net/feed")]
    [InlineData(SourceType.Feed, "ftp://example.com/feed")]
    [InlineData(SourceType.PageWatch, "javascript:alert(1)")]
    [InlineData(SourceType.Reddit, "r/a")]
    [InlineData(SourceType.Reddit, "zwei worte")]
    [InlineData(SourceType.XAccount, "@viel_zu_langer_name")]
    [InlineData(SourceType.GithubSearch, "   ")]
    public void Ungueltige_Werte_sind_VALIDATION(SourceType type, string value)
    {
        var error = Assert.Throws<BridgeException>(() => SourceValidator.NormalizeValue(type, value));
        Assert.Equal(BridgeErrorCodes.Validation, error.Code);
        Assert.False(string.IsNullOrWhiteSpace(error.Message));
    }

    [Fact]
    public void Zu_lange_Suchanfrage_ist_VALIDATION()
    {
        Assert.Throws<BridgeException>(() => SourceValidator.NormalizeValue(SourceType.XSearch, new string('a', SourceValidator.MaxTextLength + 1)));
    }

    [Fact]
    public void Typ_aus_Spaltentext()
    {
        Assert.Equal(SourceType.YoutubeChannel, SourceValidator.ParseType("YOUTUBE_CHANNEL"));
        Assert.Equal(BridgeErrorCodes.Validation, Assert.Throws<BridgeException>(() => SourceValidator.ParseType("RSS")).Code);
        Assert.Equal(BridgeErrorCodes.Validation, Assert.Throws<BridgeException>(() => SourceValidator.ParseType(null)).Code);
    }

    [Fact]
    public void Anzeigename_leer_wird_null()
    {
        Assert.Null(SourceValidator.NormalizeLabel("  "));
        Assert.Equal("r/ClaudeAI", SourceValidator.NormalizeLabel(" r/ClaudeAI "));
    }

    [Theory]
    [InlineData(SourceType.HnShow, "30", true)]
    [InlineData(SourceType.GithubSearch, "topic:x", true)]
    [InlineData(SourceType.XSearch, "\"Built with Claude\"", true)]
    [InlineData(SourceType.XSearch, "claude code", false)]
    [InlineData(SourceType.HnStories, "100", false)]
    [InlineData(SourceType.Feed, "https://a.b/", false)]
    public void Showcase_Voreinstellung_je_Typ(SourceType type, string value, bool expected)
    {
        Assert.Equal(expected, SourceValidator.DefaultShowcase(type, value));
    }
}
