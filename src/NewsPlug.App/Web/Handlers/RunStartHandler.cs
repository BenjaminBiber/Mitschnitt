using System.Text.Json;
using NewsPlug.Core.Bridge;
using NewsPlug.Core.Pipeline;
using NewsPlug.Core.Storage.Repositories;

namespace NewsPlug.App.Web.Handlers;

/// <summary>Bridge-Anfrage <c>run.start</c>: startet einen manuellen Lauf; <c>CONFLICT</c>, wenn schon einer aktiv ist.</summary>
public sealed class RunStartHandler(RunLauncher launcher) : IBridgeHandler
{
    public string Type => "run.start";

    public Task<object?> HandleAsync(JsonElement? payload, CancellationToken cancellationToken)
    {
        if (!launcher.TryStart(RunTrigger.Manual))
        {
            throw new BridgeException(BridgeErrorCodes.Conflict, "Es läuft bereits ein Lauf – bitte warten, bis er fertig ist.");
        }

        return Task.FromResult<object?>(new { Started = true });
    }
}
