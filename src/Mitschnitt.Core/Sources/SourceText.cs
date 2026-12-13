using System.Net;
using System.Text.RegularExpressions;

namespace Mitschnitt.Core.Sources;

/// <summary>Hilfen für Texte aus Quellen.</summary>
public static partial class SourceText
{
    /// <summary>Höchstlänge von <c>findings.text</c>.</summary>
    public const int MaxTextLength = 4000;

    /// <summary>Entfernt HTML-Tags, dekodiert Entitäten, fasst Leerraum zusammen und kürzt auf <see cref="MaxTextLength"/>.</summary>
    public static string Clean(string? html)
    {
        if (string.IsNullOrWhiteSpace(html))
        {
            return string.Empty;
        }

        var text = WebUtility.HtmlDecode(TagRegex().Replace(html, " "));
        text = SpaceRegex().Replace(text, " ").Trim();
        return text.Length <= MaxTextLength ? text : text[..MaxTextLength];
    }

    [GeneratedRegex("<[^>]*>")]
    private static partial Regex TagRegex();

    [GeneratedRegex(@"\s+")]
    private static partial Regex SpaceRegex();
}
