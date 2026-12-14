using Mitschnitt.Core.Sources;
using Mitschnitt.Core.Storage.Repositories;

namespace Mitschnitt.Core.Tests.Sources;

public sealed class SourceBlocklistTests
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 1, 8, 0, 0, TimeSpan.Zero);

    private static SourceBlocklist List(params (SourceBlockKind Kind, string Value)[] blocks) =>
        new(blocks.Select((b, i) => new SourceBlock { Id = i + 1, Kind = b.Kind, Value = b.Value, CreatedAt = T0 }));

    private static Finding Finding(string url, FetchPath path = FetchPath.Direct, string? author = null, string text = "") => new()
    {
        ExternalId = "1",
        Url = url,
        Title = "Titel",
        Text = text,
        Author = author,
        FetchPath = path,
        FirstSeenAt = T0,
    };

    [Theory]
    [InlineData("https://beispiel.de/artikel", true)]
    [InlineData("http://beispiel.de", true)]
    [InlineData("https://WWW.Beispiel.DE/a", true)]
    [InlineData("https://news.beispiel.de/a", true)]
    [InlineData("https://a.b.beispiel.de:8443/a", true)]
    [InlineData("https://beispiel.de./a", true)]
    [InlineData("https://xbeispiel.de/a", false)]
    [InlineData("https://beispiel.de.evil.com/a", false)]
    [InlineData("https://anderes.de/?u=beispiel.de", false)]
    [InlineData("ftp://beispiel.de/datei", false)]
    [InlineData("kein link", false)]
    [InlineData(null, false)]
    public void Domain_trifft_sich_und_alle_Unterdomains(string? url, bool blocked)
    {
        var list = List((SourceBlockKind.Domain, "beispiel.de"));

        Assert.Equal(blocked, list.IsBlockedUrl(url));
    }

    [Fact]
    public void IDN_Adressen_treffen_die_Punycode_Sperre()
    {
        var list = List((SourceBlockKind.Domain, "xn--bcher-kva.de"));

        Assert.True(list.IsBlockedUrl("https://www.bücher.de/neu"));
        Assert.True(list.IsBlockedUrl("https://shop.xn--bcher-kva.de/"));
    }

    [Theory]
    [InlineData("https://www.reddit.com/r/LocalLLaMA/comments/abc/titel/", true)]
    [InlineData("https://old.reddit.com/r/localllama/", true)]
    [InlineData("https://www.reddit.com/r/ClaudeAI/comments/abc/", false)]
    [InlineData("https://x.com/SimonW/status/1", true)]
    [InlineData("https://twitter.com/simonw", true)]
    [InlineData("https://x.com/search?q=simonw", false)]
    [InlineData("https://x.com/i/status/1", false)]
    [InlineData("https://github.com/Octocat/hello-world", true)]
    [InlineData("https://github.com/orgs/octocat/repositories", true)]
    [InlineData("https://github.com/topics/octocat", false)]
    [InlineData("https://gist.github.com/octocat/1", false)]
    public void Konten_werden_aus_Adressen_gelesen(string url, bool blocked)
    {
        var list = List(
            (SourceBlockKind.Subreddit, "localllama"),
            (SourceBlockKind.XAccount, "simonw"),
            (SourceBlockKind.GithubOwner, "octocat"));

        Assert.Equal(blocked, list.IsBlockedUrl(url));
    }

    [Theory]
    [InlineData(SourceBlockKind.XAccount, "@SimonW", true)]
    [InlineData(SourceBlockKind.Subreddit, "r/LocalLLaMA", true)]
    [InlineData(SourceBlockKind.Subreddit, "/r/localllama/", true)]
    [InlineData(SourceBlockKind.Domain, "https://sub.beispiel.de/", true)]
    [InlineData(SourceBlockKind.GithubOwner, "octocat", false)]
    public void Art_und_Wert_werden_ohne_Beachtung_der_Schreibweise_verglichen(SourceBlockKind kind, string value, bool blocked)
    {
        var list = List((SourceBlockKind.XAccount, "simonw"), (SourceBlockKind.Subreddit, "localllama"), (SourceBlockKind.Domain, "beispiel.de"));

        Assert.Equal(blocked, list.IsBlocked(kind, value));
    }

    [Theory]
    [InlineData(SourceType.Reddit, "LocalLLaMA", true)]
    [InlineData(SourceType.Reddit, "ClaudeAI", false)]
    [InlineData(SourceType.XAccount, "SimonW", true)]
    [InlineData(SourceType.XAccount, "AnthropicAI", false)]
    [InlineData(SourceType.Feed, "https://www.beispiel.de/feed.xml", true)]
    [InlineData(SourceType.PageWatch, "https://blog.beispiel.de/news", true)]
    [InlineData(SourceType.Feed, "https://anderes.de/feed", false)]
    [InlineData(SourceType.HnStories, "100", false)]
    [InlineData(SourceType.GithubSearch, "topic:mcp", false)]
    public void Quelle_wird_ueber_Konto_oder_Adresse_erkannt(SourceType type, string value, bool blocked)
    {
        var list = List((SourceBlockKind.Subreddit, "localllama"), (SourceBlockKind.XAccount, "simonw"), (SourceBlockKind.Domain, "beispiel.de"));

        Assert.Equal(blocked, list.IsBlocked(new Source { Type = type, Value = value }));
    }

    [Theory]
    [InlineData("reddit.com", SourceType.Reddit, "LocalLLaMA")]
    [InlineData("x.com", SourceType.XSearch, "\"built with\"")]
    [InlineData("twitter.com", SourceType.XAccount, "simonw")]
    [InlineData("github.com", SourceType.GithubSearch, "topic:mcp")]
    [InlineData("youtube.com", SourceType.YoutubeChannel, "UCXZCJLdBC09xxGZ6gcdrc6A")]
    [InlineData("ycombinator.com", SourceType.HnShow, "30")]
    public void Domain_des_Dienstes_sperrt_alle_Quellen_dieser_Art(string domain, SourceType type, string value)
    {
        Assert.True(List((SourceBlockKind.Domain, domain)).IsBlocked(new Source { Type = type, Value = value }));
    }

    [Fact]
    public void Fundstueck_wird_ueber_Adresse_Absender_und_verlinkte_Adresse_geprueft()
    {
        var list = List((SourceBlockKind.Domain, "beispiel.de"), (SourceBlockKind.XAccount, "spammer"));
        var reddit = new Source { Id = 1, Type = SourceType.Reddit, Value = "LocalLLaMA" };
        var x = new Source { Id = 2, Type = SourceType.XSearch, Value = "claude" };

        Assert.NotNull(list.Match(Finding("https://news.beispiel.de/a")));
        Assert.NotNull(list.Match(Finding("https://www.reddit.com/r/LocalLLaMA/comments/1/", FetchPath.RedditApi,
            text: "https://beispiel.de/artikel.\n\nSiehe dort."), reddit));
        Assert.NotNull(list.Match(Finding("https://x.com/i/status/9", FetchPath.WebSearch, author: "@Spammer"), x));
        Assert.NotNull(list.Match(Finding("https://x.com/jemand/status/9", FetchPath.XApi, text: "Neu: https://www.beispiel.de/x!")));
        Assert.Null(list.Match(Finding("https://anderes.de/blog", text: "Zitat von https://beispiel.de/")));
        Assert.Null(list.Match(Finding("https://www.reddit.com/r/LocalLLaMA/comments/2/", FetchPath.RedditApi, text: "nur Text"), reddit));
    }

    [Fact]
    public void Fundstueck_einer_gesperrten_Quelle_ist_gesperrt()
    {
        var list = List((SourceBlockKind.Subreddit, "localllama"));
        var source = new Source { Id = 1, Type = SourceType.Reddit, Value = "LocalLLaMA" };

        Assert.NotNull(list.Match(Finding("https://ziel.example/artikel", FetchPath.WebSearch), source));
    }

    [Fact]
    public void GitHub_Fundstueck_wird_ueber_den_Owner_geprueft()
    {
        var list = List((SourceBlockKind.GithubOwner, "octocat"));
        var source = new Source { Id = 1, Type = SourceType.GithubSearch, Value = "topic:mcp" };

        Assert.NotNull(list.Match(Finding("https://octocat.example/", author: "OctoCat"), source));
        Assert.NotNull(list.Match(Finding("https://github.com/octocat/repo"), source));
    }

    [Fact]
    public void Leere_Liste_trifft_nie()
    {
        var empty = SourceBlocklist.Empty;

        Assert.True(empty.IsEmpty);
        Assert.False(empty.IsBlockedUrl("https://beispiel.de/"));
        Assert.Null(empty.Match(new Source { Type = SourceType.Reddit, Value = "x" }));
        Assert.Empty(empty.PromptEntries());
    }

    [Fact]
    public void Prompt_und_Abrufverbote_nennen_Domains_und_Konten_als_Adresse()
    {
        var list = List(
            (SourceBlockKind.Domain, "beispiel.de"),
            (SourceBlockKind.XAccount, "simonw"),
            (SourceBlockKind.Subreddit, "localllama"),
            (SourceBlockKind.GithubOwner, "octocat"));

        Assert.Equal(["beispiel.de", "x.com/simonw", "reddit.com/r/localllama", "github.com/octocat"], list.PromptEntries());
        Assert.Equal(["beispiel.de"], list.Domains());
    }
}
