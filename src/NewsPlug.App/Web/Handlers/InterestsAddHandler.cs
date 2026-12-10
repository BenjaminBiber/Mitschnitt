using System.Text.Json;
using NewsPlug.Core.Bridge;
using NewsPlug.Core.Interests;

namespace NewsPlug.App.Web.Handlers;

/// <summary>Bridge-Anfrage <c>interests.add</c> <c>{name, description?}</c>: legt ein eigenes Thema an (ausgewählt).</summary>
public sealed class InterestsAddHandler(InterestCatalog catalog) : IBridgeHandler
{
    public string Type => "interests.add";

    public Task<object?> HandleAsync(JsonElement? payload, CancellationToken cancellationToken)
    {
        var item = catalog.Add(BridgePayload.OptionalString(payload, "name"), BridgePayload.OptionalString(payload, "description"));
        return Task.FromResult<object?>(new { Item = item });
    }
}
