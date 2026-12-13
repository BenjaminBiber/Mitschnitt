using Mitschnitt.Desktop.Content;

namespace Mitschnitt.Desktop.Tests.Content;

public sealed class WebViewContentModesTests
{
    [Theory]
    [InlineData("folder", true, WebViewContentMode.FolderMapping)]
    [InlineData(" Folder ", true, WebViewContentMode.FolderMapping)]
    [InlineData("server", true, WebViewContentMode.LocalServer)]
    [InlineData(null, true, WebViewContentMode.LocalServer)]
    [InlineData("ordner", true, WebViewContentMode.LocalServer)]
    [InlineData("folder", false, WebViewContentMode.LocalServer)]
    public void Ordnerzuordnung_nur_auf_ausdruecklichen_Wunsch_und_nur_unter_Windows(string? value, bool windows, WebViewContentMode expected)
    {
        Assert.Equal(expected, WebViewContentModes.Parse(value, windows));
    }
}
