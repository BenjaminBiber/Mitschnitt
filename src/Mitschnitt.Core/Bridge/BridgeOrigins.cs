namespace Mitschnitt.Core.Bridge;

/// <summary>
/// Virtuelle Hosts der WebView2 (WPF-App) und Herkunftsprüfung (research.md › R13). Die Avalonia-Hülle lädt die
/// Oberfläche von einem lokalen Server und prüft gegen dessen Ursprung (<see cref="IsSameOrigin"/>).
/// </summary>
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

    /// <summary>
    /// <c>true</c>, wenn <paramref name="url"/> auf dem Ursprung <paramref name="origin"/> liegt (Schema, Host und Port
    /// gleich). Die Avalonia-Hülle prüft damit Navigationen gegen die Adresse ihres lokalen Servers.
    /// </summary>
    public static bool IsSameOrigin(string? url, Uri origin)
    {
        ArgumentNullException.ThrowIfNull(origin);
        return Uri.TryCreate(url, UriKind.Absolute, out var uri)
            && string.Equals(uri.Scheme, origin.Scheme, StringComparison.OrdinalIgnoreCase)
            && string.Equals(uri.Host, origin.Host, StringComparison.OrdinalIgnoreCase)
            && uri.Port == origin.Port;
    }

    /// <summary>
    /// Echter Weblink (<c>http(s)</c>, nicht die eigenen Hosts und nicht der eigene Rechner), der im Standardbrowser
    /// öffnen darf.
    /// </summary>
    public static bool IsExternalWebUrl(string? url)
    {
        return Uri.TryCreate(url, UriKind.Absolute, out var uri)
            && (uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp)
            && !uri.IsLoopback
            && !string.Equals(uri.Host, AppHost, StringComparison.OrdinalIgnoreCase)
            && !string.Equals(uri.Host, MediaHost, StringComparison.OrdinalIgnoreCase);
    }
}
