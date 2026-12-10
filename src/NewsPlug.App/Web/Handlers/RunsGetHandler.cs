using System.Text.Json;
using NewsPlug.Core.Bridge;
using NewsPlug.Core.Pipeline;

namespace NewsPlug.App.Web.Handlers;

/// <summary>Bridge-Anfrage <c>runs.get</c> <c>{id}</c>: Lauf mit Schritten, Hinweisen und Verbrauch.</summary>
public sealed class RunsGetHandler(RunDetails runs) : IBridgeHandler
{
    public string Type => "runs.get";

    public Task<object?> HandleAsync(JsonElement? payload, CancellationToken cancellationToken)
    {
        var id = BridgePayload.RequireId(payload);
        var run = runs.Get(id) ?? throw new BridgeException(BridgeErrorCodes.NotFound, "Diesen Lauf gibt es nicht.");
        return Task.FromResult<object?>(run);
    }
}
