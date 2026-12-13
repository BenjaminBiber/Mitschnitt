using Mitschnitt.Core.Selection;

namespace Mitschnitt.Core.Tests.Selection;

public sealed class TopicKeyTests
{
    [Fact]
    public void Macht_GitHub_Adressen_zu_github_owner_repo() =>
        Assert.Equal("github:foo/bar", TopicKey.For("https://GitHub.com/Foo/Bar/?utm_source=x#readme"));

    [Fact]
    public void Entfernt_git_Endung_bei_GitHub() =>
        Assert.Equal("github:foo/bar", TopicKey.For("https://github.com/foo/bar.git"));

    [Theory]
    [InlineData("https://arxiv.org/abs/2501.01234v2")]
    [InlineData("https://arxiv.org/pdf/2501.01234v3.pdf")]
    public void Macht_arXiv_Adressen_zu_arxiv_id_ohne_Version(string url) =>
        Assert.Equal("arxiv:2501.01234", TopicKey.For(url));

    [Theory]
    [InlineData("https://www.youtube.com/watch?v=abc123&t=5")]
    [InlineData("https://youtu.be/abc123")]
    [InlineData("https://m.youtube.com/shorts/abc123")]
    public void Macht_YouTube_Adressen_zu_yt_video(string url) =>
        Assert.Equal("yt:abc123", TopicKey.For(url));

    [Fact]
    public void Schreibt_den_Host_klein_und_entfernt_Tracking_Parameter() =>
        Assert.Equal("https://example.com/Post?id=7", TopicKey.For("https://Example.com/Post?utm_medium=a&id=7"));

    [Fact]
    public void Nimmt_den_Repo_Link_aus_dem_Text() =>
        Assert.Equal("github:foo/bar", TopicKey.For("https://x.com/a/status/1", "Neu: https://github.com/foo/bar ist da"));

    [Fact]
    public void Entfernt_utm_fbclid_gclid_und_ref() =>
        Assert.Equal("https://example.com/a?q=x", TopicKey.For("https://example.com/a?utm_campaign=c&fbclid=1&gclid=2&ref=hn&q=x"));

    [Fact]
    public void Entfernt_den_Schraegstrich_am_Ende_und_das_Fragment() =>
        Assert.Equal("https://example.com/blog/post", TopicKey.For("https://example.com/blog/post/#teil-2"));

    [Fact]
    public void Laesst_Unlesbares_getrimmt_stehen() =>
        Assert.Equal("kein link", TopicKey.For("  kein link "));
}
