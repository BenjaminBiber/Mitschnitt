using System.Text.Json;
using Mitschnitt.Core.Bridge;
using Mitschnitt.Core.Sources;

namespace Mitschnitt.App.Web.Handlers;

/// <summary>Bridge-Anfrage <c>sources.add</c> <c>{type, value, label?, isShowcaseSource?}</c>: legt eine geprüfte Quelle an.</summary>
public sealed class SourcesAddHandler(SourceCatalog catalog) : IBridgeHandler
{
    public string Type => "sources.add";

    public Task<object?> HandleAsync(JsonElement? payload, CancellationToken cancellationToken)
    {
        var type = BridgePayload.OptionalString(payload, "type");
        var input = new SourceInput(
            BridgePayload.OptionalString(payload, "value"),
            BridgePayload.OptionalString(payload, "label"),
            BridgePayload.OptionalBool(payload, "isShowcaseSource"));
        return Task.FromResult<object?>(catalog.Add(type, input));
    }
}
