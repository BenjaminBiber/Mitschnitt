using System.Text.Json;
using Mitschnitt.Core.Bridge;
using Mitschnitt.Core.Sources;

namespace Mitschnitt.Host.Handlers;

/// <summary>Bridge-Anfrage <c>sources.update</c> <c>{id, value, label?, isShowcaseSource?, unblock?}</c>: ändert eine Quelle; der Typ bleibt.</summary>
public sealed class SourcesUpdateHandler(SourceCatalog catalog) : IBridgeHandler
{
    public string Type => "sources.update";

    public Task<object?> HandleAsync(JsonElement? payload, CancellationToken cancellationToken)
    {
        var id = BridgePayload.RequireId(payload);
        var input = new SourceInput(
            BridgePayload.OptionalString(payload, "value"),
            BridgePayload.OptionalString(payload, "label"),
            BridgePayload.OptionalBool(payload, "isShowcaseSource"),
            BridgePayload.OptionalBool(payload, "unblock", false));
        return Task.FromResult<object?>(catalog.Update(id, input));
    }
}
