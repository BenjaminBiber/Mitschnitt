using Mitschnitt.Core.Bridge;

namespace Mitschnitt.Core.Tests.Bridge;

public sealed class BridgeOriginsTests
{
    [Theory]
    [InlineData("https://app.mitschnitt.invalid/")]
    [InlineData("https://app.mitschnitt.invalid/index.html")]
    [InlineData("https://APP.mitschnitt.invalid/#/folgen")]
    public void App_Herkunft_ist_erlaubt(string source)
    {
        Assert.True(BridgeOrigins.IsAppSource(source));
    }

    [Theory]
    [InlineData("http://app.mitschnitt.invalid/")]
    [InlineData("https://app.mitschnitt.invalid:8443/")]
    [InlineData("https://media.mitschnitt.invalid/a.mp3")]
    [InlineData("https://app.mitschnitt.invalid.evil.com/")]
    [InlineData("https://evil.com/?https://app.mitschnitt.invalid/")]
    [InlineData("file:///C:/app/index.html")]
    [InlineData("about:blank")]
    [InlineData("")]
    [InlineData(null)]
    public void Fremde_Herkunft_ist_nicht_erlaubt(string? source)
    {
        Assert.False(BridgeOrigins.IsAppSource(source));
    }

    [Theory]
    [InlineData("https://example.com/artikel", true)]
    [InlineData("http://example.com/", true)]
    [InlineData("mailto:a@b.de", false)]
    [InlineData("file:///C:/Windows/notepad.exe", false)]
    [InlineData("javascript:alert(1)", false)]
    [InlineData("https://app.mitschnitt.invalid/", false)]
    [InlineData("https://media.mitschnitt.invalid/a.mp3", false)]
    [InlineData("kein link", false)]
    [InlineData("http://127.0.0.1:5000/index.html", false)]
    [InlineData("http://localhost/", false)]
    public void Externe_Weblinks_werden_erkannt(string url, bool expected)
    {
        Assert.Equal(expected, BridgeOrigins.IsExternalWebUrl(url));
    }

    [Theory]
    [InlineData("http://127.0.0.1:5000/index.html?k=1", true)]
    [InlineData("http://127.0.0.1:5000/media/a.mp3", true)]
    [InlineData("http://127.0.0.1:5001/index.html", false)]
    [InlineData("https://127.0.0.1:5000/", false)]
    [InlineData("http://localhost:5000/", false)]
    [InlineData("about:blank", false)]
    [InlineData(null, false)]
    public void Eigener_Ursprung_wird_genau_geprueft(string? url, bool expected)
    {
        Assert.Equal(expected, BridgeOrigins.IsSameOrigin(url, new Uri("http://127.0.0.1:5000")));
    }
}
