using Avalonia.Controls;

namespace Mitschnitt.Desktop.Content;

/// <summary>
/// Inhaltsquelle, die das native WebView einrichten muss, bevor die erste Seite lädt (Ordnerzuordnung unter Windows). Das
/// Hauptfenster navigiert dann erst nach <see cref="Apply"/>.
/// </summary>
public interface IWebViewAdapterSetup
{
    /// <summary>Richtet das WebView ein; wirft, wenn das nicht geht.</summary>
    void Apply(NativeWebView webView);
}
