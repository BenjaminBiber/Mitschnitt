using System.Text.Json;
using Mitschnitt.Core.Bridge;
using Mitschnitt.Core.Updates;

namespace Mitschnitt.App.Web.Handlers;

/// <summary>
/// Bridge-Anfrage <c>update.install</c>: lädt das gefundene Update und startet die App neu. Ein aktiver Lauf
/// setzt danach fort (spec.md › Randfälle); bei Erfolg endet der Prozess, bevor die Antwort ankommt.
/// </summary>
public sealed class UpdateInstallHandler(UpdateCoordinator updates) : IBridgeHandler
{
    public string Type => "update.install";

    public async Task<object?> HandleAsync(JsonElement? payload, CancellationToken cancellationToken)
    {
        if (updates.State.Status is not (UpdateStatus.Available or UpdateStatus.Error or UpdateStatus.Downloading))
        {
            throw new BridgeException(BridgeErrorCodes.Conflict, "Es ist kein Update zur Installation bereit.");
        }

        return await updates.InstallAsync(cancellationToken);
    }
}
