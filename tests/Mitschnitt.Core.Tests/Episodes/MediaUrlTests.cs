using Mitschnitt.Core.Episodes;

namespace Mitschnitt.Core.Tests.Episodes;

public sealed class MediaUrlTests
{
    [Theory]
    [InlineData("2026/12/folge 1.mp3", "https://media.mitschnitt.invalid/2026/12/folge%201.mp3")]
    [InlineData("2026\\12\\ä.mp3", "https://media.mitschnitt.invalid/2026/12/%C3%A4.mp3")]
    [InlineData("media/1.mp3", "https://media.mitschnitt.invalid/1.mp3")]
    public void Relativer_Pfad_wird_zur_Medien_URL(string path, string expected)
    {
        Assert.Equal(expected, MediaUrl.For(path));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("../secrets.dat")]
    [InlineData("a/../../x.mp3")]
    [InlineData("C:\\Windows\\x.mp3")]
    [InlineData("/etc/x.mp3")]
    public void Ungueltige_Pfade_ergeben_null(string? path)
    {
        Assert.Null(MediaUrl.For(path));
        Assert.Null(MediaUrl.FullPath("C:\\media", path));
    }

    [Theory]
    [InlineData("/media/", "2026/folge 1.mp3", "/media/2026/folge%201.mp3")]
    [InlineData("http://127.0.0.1:5000/media/", "media/1.mp3", "http://127.0.0.1:5000/media/1.mp3")]
    public void Basis_laesst_sich_waehlen(string baseUrl, string path, string expected)
    {
        Assert.Equal(expected, MediaUrl.For(path, baseUrl));
        Assert.Null(MediaUrl.For("../x.mp3", baseUrl));
    }

    [Fact]
    public void Standardbasis_ist_der_Medien_Host_der_WPF_App()
    {
        Assert.Equal("https://media.mitschnitt.invalid/", MediaUrl.DefaultBase);
    }

    [Theory]
    [InlineData("media/")]
    [InlineData("/media")]
    [InlineData("//evil.com/")]
    [InlineData("file:///media/")]
    [InlineData("javascript:alert(1)/")]
    public void Ungueltige_Basis_wird_abgelehnt(string baseUrl)
    {
        var before = MediaUrl.Base;

        Assert.Throws<ArgumentException>(() => MediaUrl.UseBase(baseUrl));
        Assert.Equal(before, MediaUrl.Base);
    }

    [Fact]
    public void Voller_Pfad_liegt_im_Medienordner()
    {
        Assert.Equal(Path.Combine("C:\\media", "2026", "1.mp3"), MediaUrl.FullPath("C:\\media", "media/2026/1.mp3"));
    }
}
