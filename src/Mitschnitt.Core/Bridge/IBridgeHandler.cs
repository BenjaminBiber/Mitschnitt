using System.Text.Json;

namespace Mitschnitt.Core.Bridge;

/// <summary>Beantwortet einen Anfragetyp der Bridge (contracts/webview-bridge.md › Anfragen).</summary>
public interface IBridgeHandler
{
    /// <summary>Anfragetyp, z. B. <c>app.version</c>.</summary>
    string Type { get; }

    /// <summary>
    /// Verarbeitet die Anfrage und liefert die Nutzdaten der Antwort. Fachliche Fehler als
    /// <see cref="BridgeException"/>; alles andere wird zu <c>INTERNAL</c>.
    /// </summary>
    Task<object?> HandleAsync(JsonElement? payload, CancellationToken cancellationToken);
}
