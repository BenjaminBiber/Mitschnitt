namespace Mitschnitt.Core.Bridge;

/// <summary>Virtuelle Hosts der WebView und Herkunftsprüfung (research.md › R13).</summary>
public static class BridgeOrigins
{
    /// <summary>Host der gebündelten Oberfläche (<c>wwwroot</c>).</summary>
    public const string AppHost = "app.mitschnitt.invalid";

    /// <summary>Host des Medienordners.</summary>
    public const string MediaHost = "media.mitschnitt.invalid";

    /// <summary>Startseite der Oberfläche.</summary>
    public const string AppStartUrl = "https://" + AppHost + "/index.html";

    /// <summary>Nur Nachrichten und Navigationen von <c>https://app.mitschnitt.invalid</c> sind erlaubt.</summary>
    public static bool IsAppSource(string? source)
    {
        return Uri.TryCreate(source, UriKind.Absolute, out var uri)
            && uri.Scheme == Uri.UriSchemeHttps
            && uri.IsDefaultPort
            && string.Equals(uri.Host, AppHost, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Echter Weblink (<c>http(s)</c>, nicht die eigenen Hosts), der im Standardbrowser öffnen darf.</summary>
    public static bool IsExternalWebUrl(string? url)
    {
        return Uri.TryCreate(url, UriKind.Absolute, out var uri)
            && (uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp)
            && !string.Equals(uri.Host, AppHost, StringComparison.OrdinalIgnoreCase)
            && !string.Equals(uri.Host, MediaHost, StringComparison.OrdinalIgnoreCase);
    }
}
