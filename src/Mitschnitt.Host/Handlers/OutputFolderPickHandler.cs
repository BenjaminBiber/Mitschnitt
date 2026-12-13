using System.Text.Json;
using Mitschnitt.Core.Bridge;
using Mitschnitt.Host.Abstractions;

namespace Mitschnitt.Host.Handlers;

/// <summary>Bridge-Anfrage <c>outputFolder.pick</c>: nativer Ordnerdialog; <c>{path}</c> oder <c>{path: null}</c> bei Abbruch.</summary>
public sealed class OutputFolderPickHandler(IFolderPicker picker) : IBridgeHandler
{
    public string Type => "outputFolder.pick";

    public async Task<object?> HandleAsync(JsonElement? payload, CancellationToken cancellationToken)
    {
        try
        {
            var path = await picker.PickFolderAsync("Ausgabeordner für die Folgen wählen", cancellationToken);
            return new { Path = path };
        }
        catch (InvalidOperationException)
        {
            throw new BridgeException(BridgeErrorCodes.Unavailable, "Der Ordnerdialog ist gerade nicht verfügbar.");
        }
    }
}
