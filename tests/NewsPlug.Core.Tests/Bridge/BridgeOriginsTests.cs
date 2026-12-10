using NewsPlug.Core.Bridge;

namespace NewsPlug.Core.Tests.Bridge;

public sealed class BridgeOriginsTests
{
    [Theory]
    [InlineData("https://app.newsplug.invalid/")]
    [InlineData("https://app.newsplug.invalid/index.html")]
    [InlineData("https://APP.newsplug.invalid/#/folgen")]
    public void App_Herkunft_ist_erlaubt(string source)
    {
        Assert.True(BridgeOrigins.IsAppSource(source));
    }

    [Theory]
    [InlineData("http://app.newsplug.invalid/")]
    [InlineData("https://app.newsplug.invalid:8443/")]
    [InlineData("https://media.newsplug.invalid/a.mp3")]
    [InlineData("https://app.newsplug.invalid.evil.com/")]
    [InlineData("https://evil.com/?https://app.newsplug.invalid/")]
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
    [InlineData("https://app.newsplug.invalid/", false)]
    [InlineData("https://media.newsplug.invalid/a.mp3", false)]
    [InlineData("kein link", false)]
    public void Externe_Weblinks_werden_erkannt(string url, bool expected)
    {
        Assert.Equal(expected, BridgeOrigins.IsExternalWebUrl(url));
    }
}
