using Mitschnitt.Core.Bridge;
using Mitschnitt.Core.Sources;
using Mitschnitt.Core.Storage.Repositories;

namespace Mitschnitt.Core.Tests.Sources;

public sealed class SourceBlockNormalizerTests
{
    [Theory]
    [InlineData("beispiel.de", "beispiel.de")]
    [InlineData("  Beispiel.DE  ", "beispiel.de")]
    [InlineData("www.beispiel.de", "beispiel.de")]
    [InlineData("https://www.beispiel.de/pfad?x=1#a", "beispiel.de")]
    [InlineData("http://beispiel.de:8080/", "beispiel.de")]
    [InlineData("HTTPS://News.Beispiel.de", "news.beispiel.de")]
    [InlineData("beispiel.de.", "beispiel.de")]
    [InlineData("https://nutzer:geheim@beispiel.de/", "beispiel.de")]
    [InlineData("bücher.de", "xn--bcher-kva.de")]
    [InlineData("https://www.BÜCHER.de/", "xn--bcher-kva.de")]
    [InlineData("xn--bcher-kva.de", "xn--bcher-kva.de")]
    [InlineData("beispiel.co.uk/artikel", "beispiel.co.uk")]
    public void Domain_wird_vereinheitlicht(string input, string expected)
    {
        Assert.Equal(expected, SourceBlockNormalizer.Normalize(SourceBlockKind.Domain, input));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("de")]
    [InlineData("localhost")]
    [InlineData("192.168.0.1")]
    [InlineData("http://[::1]/")]
    [InlineData("kein domain.de")]
    [InlineData("-beispiel.de")]
    [InlineData("ftp://beispiel.de")]
    public void Ungueltige_Domain_ist_VALIDATION(string input)
    {
        var error = Assert.Throws<BridgeException>(() => SourceBlockNormalizer.Normalize(SourceBlockKind.Domain, input));
        Assert.Equal(BridgeErrorCodes.Validation, error.Code);
    }

    [Theory]
    [InlineData(SourceBlockKind.XAccount, "@SimonW", "simonw")]
    [InlineData(SourceBlockKind.XAccount, "simonw", "simonw")]
    [InlineData(SourceBlockKind.XAccount, "https://x.com/SimonW", "simonw")]
    [InlineData(SourceBlockKind.XAccount, "https://twitter.com/simonw/status/123", "simonw")]
    [InlineData(SourceBlockKind.Subreddit, "r/LocalLLaMA", "localllama")]
    [InlineData(SourceBlockKind.Subreddit, "/r/LocalLLaMA/", "localllama")]
    [InlineData(SourceBlockKind.Subreddit, "LocalLLaMA", "localllama")]
    [InlineData(SourceBlockKind.Subreddit, "https://old.reddit.com/r/AI_Agents/comments/abc", "ai_agents")]
    [InlineData(SourceBlockKind.GithubOwner, "OctoCat", "octocat")]
    [InlineData(SourceBlockKind.GithubOwner, "@octocat", "octocat")]
    [InlineData(SourceBlockKind.GithubOwner, "https://github.com/OctoCat/hello-world", "octocat")]
    [InlineData(SourceBlockKind.GithubOwner, "github.com/orgs/Anthropics", "anthropics")]
    public void Konten_werden_ohne_Praefix_und_kleingeschrieben_gespeichert(SourceBlockKind kind, string input, string expected)
    {
        Assert.Equal(expected, SourceBlockNormalizer.Normalize(kind, input));
    }

    [Theory]
    [InlineData(SourceBlockKind.XAccount, "viel_zu_langer_name_fuer_x")]
    [InlineData(SourceBlockKind.XAccount, "mit leerzeichen")]
    [InlineData(SourceBlockKind.Subreddit, "ab")]
    [InlineData(SourceBlockKind.Subreddit, "r/mit-strich")]
    [InlineData(SourceBlockKind.GithubOwner, "-octocat")]
    [InlineData(SourceBlockKind.GithubOwner, "octo_cat")]
    public void Ungueltiges_Konto_ist_VALIDATION(SourceBlockKind kind, string input)
    {
        var error = Assert.Throws<BridgeException>(() => SourceBlockNormalizer.Normalize(kind, input));
        Assert.Equal(BridgeErrorCodes.Validation, error.Code);
    }

    [Theory]
    [InlineData("DOMAIN", SourceBlockKind.Domain)]
    [InlineData("X_ACCOUNT", SourceBlockKind.XAccount)]
    [InlineData("SUBREDDIT", SourceBlockKind.Subreddit)]
    [InlineData("GITHUB_OWNER", SourceBlockKind.GithubOwner)]
    public void Art_wird_aus_Spaltentext_gelesen(string text, SourceBlockKind expected)
    {
        Assert.Equal(expected, SourceBlockNormalizer.ParseKind(text));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("domain")]
    [InlineData("KEYWORD")]
    public void Unbekannte_Art_ist_VALIDATION(string? text)
    {
        Assert.Equal(BridgeErrorCodes.Validation, Assert.Throws<BridgeException>(() => SourceBlockNormalizer.ParseKind(text)).Code);
    }
}
