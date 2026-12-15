using System.Text.Json;
using Mitschnitt.Core.Bridge;
using Mitschnitt.Core.Interests;

namespace Mitschnitt.Host.Handlers;

/// <summary>Bridge-Anfrage <c>interests.update</c> <c>{id, name, description?, channelId?}</c>: ändert ein eigenes Thema.</summary>
public sealed class InterestsUpdateHandler(InterestCatalog catalog) : IBridgeHandler
{
    public string Type => "interests.update";

    public Task<object?> HandleAsync(JsonElement? payload, CancellationToken cancellationToken)
    {
        var item = catalog.Update(
            BridgePayload.RequireId(payload), BridgePayload.OptionalString(payload, "name"), BridgePayload.OptionalString(payload, "description"),
            BridgePayload.OptionalId(payload, "channelId"));
        return Task.FromResult<object?>(new { Item = item });
    }
}
