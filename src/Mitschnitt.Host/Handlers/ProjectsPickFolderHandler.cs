using System.Text.Json;
using Mitschnitt.Core.Bridge;
using Mitschnitt.Host.Abstractions;

namespace Mitschnitt.Host.Handlers;

/// <summary>Bridge-Anfrage <c>projects.pickFolder</c>: nativer Ordnerdialog; <c>{path}</c> oder <c>{path: null}</c> bei Abbruch.</summary>
public sealed class ProjectsPickFolderHandler(IFolderPicker picker) : IBridgeHandler
{
    public string Type => "projects.pickFolder";

    public async Task<object?> HandleAsync(JsonElement? payload, CancellationToken cancellationToken)
    {
        try
        {
            var path = await picker.PickFolderAsync("Projektordner wählen", cancellationToken);
            return new { Path = path };
        }
        catch (InvalidOperationException)
        {
            throw new BridgeException(BridgeErrorCodes.Unavailable, "Der Ordnerdialog ist gerade nicht verfügbar.");
        }
    }
}
