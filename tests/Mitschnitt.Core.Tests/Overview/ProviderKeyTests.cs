using Mitschnitt.Core.Overview;

namespace Mitschnitt.Core.Tests.Overview;

public sealed class ProviderKeyTests
{
    [Theory]
    [InlineData("https://www.heise.de/news/x.html", "heise.de")]
    [InlineData("https://blog.example.com/a", "example.com")]
    [InlineData("https://www.bbc.co.uk/news", "bbc.co.uk")]
    [InlineData("https://anna.substack.com/p/x", "anna.substack.com")]
    [InlineData("https://substack.com/home", "substack.com")]
    [InlineData("https://youtu.be/abc", "youtube.com")]
    [InlineData("https://x.com/konto_a/status/1", "x.com")]
    [InlineData("http://127.0.0.1/x", "http://127.0.0.1/x")]
    [InlineData("kein Link", "kein Link")]
    public void Anbieter_ist_die_registrierbare_Domain(string url, string expected) => Assert.Equal(expected, ProviderKey.For(url));

    [Theory]
    [InlineData(80, 1.0, 1, 80)]
    [InlineData(80, 1.0, 3, 90)]
    [InlineData(80, 1.0, 9, 95)]
    [InlineData(50, 2.0, 2, 105)]
    public void Rang_aus_Punktzahl_Gewicht_und_begrenztem_Zuschlag(int score, double weight, int providers, double expected) =>
        Assert.Equal(expected, ChannelRank.Of(score, weight, providers));
}
