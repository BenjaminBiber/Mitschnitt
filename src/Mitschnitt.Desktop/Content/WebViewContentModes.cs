namespace Mitschnitt.Desktop.Content;

/// <summary>Liest den Schalter für die Inhaltsquelle.</summary>
public static class WebViewContentModes
{
    /// <summary>Umgebungsvariable des Schalters; Werte <c>server</c> (Standard) oder <c>folder</c>.</summary>
    public const string Variable = "MITSCHNITT_WEBVIEW_CONTENT";

    /// <summary>
    /// Wert der Variable als Modus. <c>folder</c> gilt nur unter Windows; sonst und bei unbekannten Werten bleibt es beim
    /// lokalen Server.
    /// </summary>
    public static WebViewContentMode Parse(string? value, bool isWindows) =>
        isWindows && string.Equals(value?.Trim(), "folder", StringComparison.OrdinalIgnoreCase)
            ? WebViewContentMode.FolderMapping
            : WebViewContentMode.LocalServer;

    /// <summary>Modus aus der Umgebung dieses Prozesses.</summary>
    public static WebViewContentMode FromEnvironment() =>
        Parse(Environment.GetEnvironmentVariable(Variable), OperatingSystem.IsWindows());
}
