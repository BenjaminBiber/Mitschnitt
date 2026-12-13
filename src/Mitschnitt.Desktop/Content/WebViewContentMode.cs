namespace Mitschnitt.Desktop.Content;

/// <summary>
/// Wie die Oberfläche ins WebView kommt (docs/plan-mac-windows.md › 3.2, F6). Standard ist überall der lokale Server auf
/// 127.0.0.1. Unter Windows schaltet <c>MITSCHNITT_WEBVIEW_CONTENT=folder</c> zum Testen auf die Ordnerzuordnung von
/// WebView2 um (<c>https://app.mitschnitt.invalid</c> wie in der WPF-App, ohne Port).
/// </summary>
public enum WebViewContentMode
{
    /// <summary>Lokaler Server (Kestrel nur auf 127.0.0.1, Zufallsport, Zugangsschlüssel).</summary>
    LocalServer,

    /// <summary>Ordnerzuordnung über das WebView2-Handle (nur Windows).</summary>
    FolderMapping,
}
