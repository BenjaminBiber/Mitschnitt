using Mitschnitt.Core.Bridge;

namespace Mitschnitt.Core.Episodes;

/// <summary>
/// Adressen und Pfade der Audiodateien unter <c>media/</c> (research.md › R13). Die Basis der Adressen setzt die Hülle
/// einmal beim Start: die WPF-App nutzt <c>https://media.mitschnitt.invalid/</c> (Standard), die Avalonia-Hülle mit
/// lokalem Server <c>/media/</c> auf dem Ursprung der Seite (docs/plan-mac-windows.md › 4.4).
/// </summary>
public static class MediaUrl
{
    /// <summary>Basis der WPF-App: eigener virtueller Host für den Medienordner.</summary>
    public const string DefaultBase = "https://" + BridgeOrigins.MediaHost + "/";

    /// <summary>Basis auf dem Ursprung der Seite, wenn ein lokaler Server den Medienordner unter <c>/media/</c> ausliefert.</summary>
    public const string SameOriginBase = "/media/";

    /// <summary>Aktuelle Basis der Adressen; endet immer auf <c>/</c>.</summary>
    public static string Base { get; private set; } = DefaultBase;

    /// <summary>Setzt die Basis; erlaubt sind <c>https://…/</c>, <c>http://…/</c> und ein Pfad wie <c>/media/</c>.</summary>
    /// <exception cref="ArgumentException">Basis ist leer, endet nicht auf <c>/</c> oder ist keine Web-Adresse.</exception>
    public static void UseBase(string baseUrl)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(baseUrl);
        var valid = baseUrl.EndsWith('/')
            && (baseUrl.StartsWith('/') && !baseUrl.StartsWith("//", StringComparison.Ordinal)
                || Uri.TryCreate(baseUrl, UriKind.Absolute, out var uri) && (uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp));
        if (!valid)
        {
            throw new ArgumentException($"Ungültige Basis für Medienadressen: {baseUrl}", nameof(baseUrl));
        }

        Base = baseUrl;
    }

    /// <summary>
    /// URL zu einem relativen Pfad unter <c>media/</c> mit der aktuellen <see cref="Base"/>, Segmente kodiert; null bei
    /// leerem, absolutem oder aus dem Medienordner herausführendem Pfad.
    /// </summary>
    public static string? For(string? relativePath) => For(relativePath, Base);

    /// <summary>Wie <see cref="For(string?)"/> mit ausdrücklicher Basis.</summary>
    public static string? For(string? relativePath, string baseUrl)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(baseUrl);
        var segments = Segments(relativePath);
        return segments is null ? null : baseUrl + string.Join('/', segments.Select(Uri.EscapeDataString));
    }

    /// <summary>Vollständiger Pfad im Medienordner oder null wie bei <see cref="For(string?)"/>.</summary>
    public static string? FullPath(string mediaFolder, string? relativePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(mediaFolder);
        var segments = Segments(relativePath);
        return segments is null ? null : Path.Combine([mediaFolder, .. segments]);
    }

    private static string[]? Segments(string? relativePath)
    {
        if (string.IsNullOrWhiteSpace(relativePath) || Path.IsPathRooted(relativePath) || relativePath.Contains(':'))
        {
            return null;
        }

        var segments = relativePath.Split(['/', '\\'], StringSplitOptions.RemoveEmptyEntries);
        if (segments.Length == 0 || segments.Any(s => s is "." or ".."))
        {
            return null;
        }

        // Ein vorangestelltes „media/“ ist der Medienordner selbst und gehört nicht zur URL.
        return string.Equals(segments[0], "media", StringComparison.OrdinalIgnoreCase) && segments.Length > 1 ? segments[1..] : segments;
    }
}
