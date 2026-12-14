using System.Globalization;
using System.Text.RegularExpressions;
using Mitschnitt.Core.Bridge;
using Mitschnitt.Core.Storage.Repositories;

namespace Mitschnitt.Core.Sources;

/// <summary>
/// Vereinheitlicht Werte der Sperrliste (data-model.md › <c>source_blocks</c>): Domains ohne Schema, Port, Pfad, <c>www.</c>
/// und abschließenden Punkt, kleingeschrieben und als Punycode; Konten ohne <c>@</c> bzw. <c>r/</c>, kleingeschrieben.
/// Ungültiges wird zu <see cref="BridgeErrorCodes.Validation"/>.
/// </summary>
public static partial class SourceBlockNormalizer
{
    private static readonly IdnMapping Idn = new();

    /// <summary>Liest die Art aus ihrem Spaltentext, z. B. <c>DOMAIN</c>.</summary>
    /// <exception cref="BridgeException">Unbekannte Art.</exception>
    public static SourceBlockKind ParseKind(string? text)
    {
        try
        {
            return DbValue.ToEnum<SourceBlockKind>(text ?? "");
        }
        catch (FormatException)
        {
            throw Invalid("Unbekannte Art der Sperre.");
        }
    }

    /// <summary>Normalisierter Wert für <paramref name="kind"/>; nimmt auch passende Adressen an.</summary>
    /// <exception cref="BridgeException">Wert passt nicht zur Art.</exception>
    public static string Normalize(SourceBlockKind kind, string? value)
    {
        var text = (value ?? "").Trim();
        if (text.Length == 0)
        {
            throw Invalid("Bitte einen Wert eintragen.");
        }

        return kind switch
        {
            SourceBlockKind.Domain => Domain(text) ?? throw Invalid("Domain angeben, z. B. beispiel.de oder https://beispiel.de/."),
            SourceBlockKind.XAccount => Account(text, XAccountPattern())
                ?? throw Invalid("X-Konto angeben, z. B. @konto (bis 15 Zeichen, Buchstaben, Ziffern, _)."),
            SourceBlockKind.Subreddit => Account(text, SubredditPattern())
                ?? throw Invalid("Subreddit angeben, z. B. r/LocalLLaMA (3–21 Zeichen, Buchstaben, Ziffern, _)."),
            SourceBlockKind.GithubOwner => Account(text, GithubOwnerPattern())
                ?? throw Invalid("GitHub-Nutzer oder -Organisation angeben, z. B. octocat oder https://github.com/octocat."),
            _ => throw Invalid("Unbekannte Art der Sperre."),
        };
    }

    /// <summary>Normalisierte Domain aus einem Host oder einer Adresse; null, wenn es keine gültige Domain ist.</summary>
    public static string? Domain(string? input)
    {
        var text = (input ?? "").Trim();
        if (text.Length == 0)
        {
            return null;
        }

        if (!text.Contains("://", StringComparison.Ordinal))
        {
            text = "http://" + text.TrimStart('/');
        }

        return Uri.TryCreate(text, UriKind.Absolute, out var uri) && uri.Scheme is "http" or "https" ? Host(uri) : null;
    }

    /// <summary>Normalisierter Host einer Adresse (<c>www.</c> entfernt); null bei IP-Adressen und ungültigen Namen.</summary>
    public static string? Host(Uri uri)
    {
        ArgumentNullException.ThrowIfNull(uri);
        if (!uri.IsAbsoluteUri || uri.HostNameType is not (UriHostNameType.Dns or UriHostNameType.Basic))
        {
            return null;
        }

        var host = uri.Host.TrimEnd('.').ToLowerInvariant();
        try
        {
            host = Idn.GetAscii(host).ToLowerInvariant();
        }
        catch (ArgumentException)
        {
            return null;
        }

        if (host.StartsWith("www.", StringComparison.Ordinal))
        {
            host = host["www.".Length..];
        }

        return DomainPattern().IsMatch(host) ? host : null;
    }

    private static string? Account(string text, Regex pattern)
    {
        var match = pattern.Match(text);
        return match.Success ? match.Groups["name"].Value.ToLowerInvariant() : null;
    }

    private static BridgeException Invalid(string message) => new(BridgeErrorCodes.Validation, message);

    [GeneratedRegex(@"^(?:[a-z0-9](?:[a-z0-9-]{0,61}[a-z0-9])?\.)+[a-z0-9](?:[a-z0-9-]{0,61}[a-z0-9])$")]
    private static partial Regex DomainPattern();

    [GeneratedRegex(@"^(?:(?:https?://)?(?:(?:www|mobile)\.)?(?:x|twitter)\.com/|@)?(?<name>[A-Za-z0-9_]{1,15})(?:[/?#].*)?$", RegexOptions.IgnoreCase)]
    private static partial Regex XAccountPattern();

    [GeneratedRegex(@"^(?:(?:https?://)?(?:(?:www|old|new|m)\.)?reddit\.com)?/?(?:r/)?(?<name>[A-Za-z0-9_]{3,21})(?:[/?#].*)?$", RegexOptions.IgnoreCase)]
    private static partial Regex SubredditPattern();

    [GeneratedRegex(@"^(?:(?:https?://)?(?:www\.)?github\.com/(?:orgs/|users/)?|@)?(?<name>[A-Za-z0-9](?:[A-Za-z0-9-]{0,38}))(?:[/?#].*)?$", RegexOptions.IgnoreCase)]
    private static partial Regex GithubOwnerPattern();
}
