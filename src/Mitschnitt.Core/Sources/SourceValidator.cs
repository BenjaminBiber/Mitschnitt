using System.Globalization;
using System.Text.RegularExpressions;
using Mitschnitt.Core.Bridge;
using Mitschnitt.Core.Storage.Repositories;

namespace Mitschnitt.Core.Sources;

/// <summary>
/// Prüft und vereinheitlicht den Wert einer Quelle je Typ (data-model.md › Quelle). Ungültiges wird zu
/// <see cref="BridgeErrorCodes.Validation"/> mit einer Meldung für die Oberfläche.
/// </summary>
public static partial class SourceValidator
{
    /// <summary>Höchste Länge einer Suchanfrage oder eines Anzeigenamens.</summary>
    public const int MaxTextLength = 256;

    /// <summary>Höchste Mindestpunktzahl für Hacker News.</summary>
    public const int MaxPoints = 100_000;

    /// <summary>Liest den Typ aus seinem Spaltentext, z. B. <c>FEED</c>.</summary>
    /// <exception cref="BridgeException">Unbekannter Typ.</exception>
    public static SourceType ParseType(string? text)
    {
        try
        {
            return DbValue.ToEnum<SourceType>(text ?? "");
        }
        catch (FormatException)
        {
            throw Invalid("Unbekannter Quellentyp.");
        }
    }

    /// <summary>Gibt den bereinigten Wert zurück, z. B. „r/LocalLLaMA“ → „LocalLLaMA“.</summary>
    /// <exception cref="BridgeException">Wert passt nicht zum Typ.</exception>
    public static string NormalizeValue(SourceType type, string? value)
    {
        var text = (value ?? "").Trim();
        if (text.Length == 0)
        {
            throw Invalid("Bitte einen Wert eintragen.");
        }

        return type switch
        {
            SourceType.HnStories or SourceType.HnShow => Points(text),
            SourceType.GithubSearch or SourceType.XSearch => Query(text),
            SourceType.YoutubeChannel => YoutubeChannel(text),
            SourceType.Feed or SourceType.PageWatch => HttpUrl(text),
            SourceType.Reddit => Subreddit(text),
            SourceType.XAccount => XAccount(text),
            _ => throw Invalid("Unbekannter Quellentyp."),
        };
    }

    /// <summary>Anzeigename ohne Leerraum; leer wird zu null.</summary>
    /// <exception cref="BridgeException">Zu lang.</exception>
    public static string? NormalizeLabel(string? label)
    {
        var text = label?.Trim();
        if (string.IsNullOrEmpty(text))
        {
            return null;
        }

        return text.Length <= MaxTextLength ? text : throw Invalid($"Der Anzeigename darf höchstens {MaxTextLength} Zeichen lang sein.");
    }

    /// <summary>Voreinstellung „Showcase-Quelle“ je Typ: Show HN, GitHub-Suche und X-Suche nach „built with“.</summary>
    public static bool DefaultShowcase(SourceType type, string value) => type switch
    {
        SourceType.HnShow or SourceType.GithubSearch => true,
        SourceType.XSearch => value.Contains("built with", StringComparison.OrdinalIgnoreCase),
        _ => false,
    };

    private static string Points(string text) =>
        int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var points) && points <= MaxPoints
            ? points.ToString(CultureInfo.InvariantCulture)
            : throw Invalid($"Mindestpunkte als ganze Zahl von 0 bis {MaxPoints} angeben.");

    private static string Query(string text) =>
        text.Length <= MaxTextLength ? text : throw Invalid($"Die Suchanfrage darf höchstens {MaxTextLength} Zeichen lang sein.");

    private static string YoutubeChannel(string text)
    {
        var match = YoutubeChannelPattern().Match(text);
        return match.Success ? match.Groups["id"].Value : throw Invalid("Kanal-ID der Form „UC…“ (24 Zeichen) oder Kanal-Link angeben.");
    }

    private static string HttpUrl(string text) =>
        Uri.TryCreate(text, UriKind.Absolute, out var uri) && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps)
            && !string.IsNullOrEmpty(uri.Host)
            ? uri.AbsoluteUri
            : throw Invalid("Vollständige Adresse mit http:// oder https:// angeben.");

    private static string Subreddit(string text)
    {
        var match = SubredditPattern().Match(text);
        return match.Success ? match.Groups["name"].Value : throw Invalid("Subreddit-Namen angeben, z. B. LocalLLaMA (3–21 Zeichen, Buchstaben, Ziffern, _).");
    }

    private static string XAccount(string text)
    {
        var match = XAccountPattern().Match(text);
        return match.Success ? match.Groups["name"].Value : throw Invalid("X-Account angeben, z. B. @AnthropicAI (bis 15 Zeichen, Buchstaben, Ziffern, _).");
    }

    private static BridgeException Invalid(string message) => new(BridgeErrorCodes.Validation, message);

    [GeneratedRegex(@"^(?:(?:https?://)?(?:www\.)?youtube\.com/channel/)?(?<id>UC[A-Za-z0-9_-]{22})/?$")]
    private static partial Regex YoutubeChannelPattern();

    [GeneratedRegex(@"^(?:(?:https?://)?(?:www\.|old\.)?reddit\.com)?/?(?:r/)?(?<name>[A-Za-z0-9_]{3,21})/?$")]
    private static partial Regex SubredditPattern();

    [GeneratedRegex(@"^(?:(?:https?://)?(?:www\.)?(?:x|twitter)\.com/|@)?(?<name>[A-Za-z0-9_]{1,15})/?$")]
    private static partial Regex XAccountPattern();
}
