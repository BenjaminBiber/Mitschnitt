using System.Text.Json;
using Mitschnitt.Core.Bridge;
using Mitschnitt.Core.Interests;

namespace Mitschnitt.Host.Handlers;

/// <summary>Bridge-Anfrage <c>interests.add</c> <c>{name, description?, area?}</c>: legt ein eigenes Thema an (ausgewählt), auf Wunsch in einem Themenbereich.</summary>
public sealed class InterestsAddHandler(InterestCatalog catalog) : IBridgeHandler
{
    public string Type => "interests.add";

    public Task<object?> HandleAsync(JsonElement? payload, CancellationToken cancellationToken)
    {
        var item = catalog.Add(BridgePayload.OptionalString(payload, "name"), BridgePayload.OptionalString(payload, "description"),
            BridgePayload.OptionalString(payload, "area"));
        return Task.FromResult<object?>(new { Item = item });
    }
}
