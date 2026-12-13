using System.Xml.Linq;
using Mitschnitt.Core.Abstractions;

namespace Mitschnitt.Platform.Common;

/// <summary>
/// Inhalt eines Windows-Toasts (Vorlage <c>ToastGeneric</c>): Titel, Text und die Route als <c>launch</c>-Argument.
/// Texte gehen als Knoteninhalt bzw. Attributwert durch den XML-Schreiber, nie als zusammengesetztes Markup.
/// </summary>
public static class ToastXml
{
    /// <summary>Liefert das Toast-XML für <paramref name="notification"/>.</summary>
    public static string For(Notification notification)
    {
        ArgumentNullException.ThrowIfNull(notification);
        var toast = new XElement(
            "toast",
            new XElement(
                "visual",
                new XElement(
                    "binding",
                    new XAttribute("template", "ToastGeneric"),
                    new XElement("text", notification.Title),
                    new XElement("text", notification.Message))));
        if (notification.Route is not null)
        {
            toast.Add(new XAttribute("launch", notification.Route));
        }

        if (notification.IsError)
        {
            // Fehler bleiben stehen, bis man sie wegklickt, wie die Sprechblase der WPF-App mit Fehlersymbol.
            toast.Add(new XAttribute("scenario", "reminder"));
        }

        return toast.ToString(SaveOptions.DisableFormatting);
    }
}
