namespace Mitschnitt.Host.Abstractions;

/// <summary>
/// Schickt Bridge-Ereignisse an die Oberfläche (contracts/webview-bridge.md › Ereignisse). Darf von jedem Thread
/// aufgerufen werden; die Hülle stellt auf ihrem UI-Thread zu. Ohne geöffnetes Fenster wird verworfen.
/// </summary>
public interface IUiEvents
{
    /// <summary>Stellt das Ereignis <paramref name="type"/> mit <paramref name="payload"/> zu.</summary>
    void Post(string type, object? payload);
}
