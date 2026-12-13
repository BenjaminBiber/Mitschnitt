using System.Xml.Linq;
using Mitschnitt.Core.Abstractions;
using Mitschnitt.Platform.Common;

namespace Mitschnitt.Platform.Tests;

public sealed class ToastXmlTests
{
    [Fact]
    public void Titel_Text_und_Route()
    {
        var toast = XElement.Parse(ToastXml.For(new Notification("Neue Folge", "KI-Woche (6:12)", "#/episodes/7")));

        Assert.Equal("#/episodes/7", toast.Attribute("launch")?.Value);
        Assert.Equal("ToastGeneric", toast.Element("visual")!.Element("binding")!.Attribute("template")!.Value);
        Assert.Equal(["Neue Folge", "KI-Woche (6:12)"], toast.Descendants("text").Select(text => text.Value));
        Assert.Null(toast.Attribute("scenario"));
    }

    [Fact]
    public void Markup_in_Texten_bleibt_Text()
    {
        const string hostile = "</text><action content=\"x\" arguments=\"y\"/><text>";
        var toast = XElement.Parse(ToastXml.For(new Notification(hostile, "a & b < c", "\" onload=\"x")));

        Assert.Empty(toast.Descendants("action"));
        Assert.Equal([hostile, "a & b < c"], toast.Descendants("text").Select(text => text.Value));
        Assert.Equal("\" onload=\"x", toast.Attribute("launch")?.Value);
    }

    [Fact]
    public void Ohne_Route_kein_Startargument_und_Fehler_bleiben_stehen()
    {
        var toast = XElement.Parse(ToastXml.For(new Notification("Lauf abgebrochen", "Analyse – Zeitlimit", IsError: true)));

        Assert.Null(toast.Attribute("launch"));
        Assert.Equal("reminder", toast.Attribute("scenario")?.Value);
    }
}
