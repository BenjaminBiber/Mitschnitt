using System.Text.Json;
using Mitschnitt.Core.Bridge;
using Mitschnitt.Core.Interests;

namespace Mitschnitt.Host.Handlers;

/// <summary>Bridge-Anfrage <c>interests.add</c> <c>{channelId, name, description?}</c>: legt ein eigenes Thema (ausgewählt) in einem Kanal an.</summary>
public sealed class InterestsAddHandler(InterestCatalog catalog) : IBridgeHandler
{
    public string Type => "interests.add";

    public Task<object?> HandleAsync(JsonElement? payload, CancellationToken cancellationToken)
    {
        var item = catalog.Add(BridgePayload.RequireId(payload, "channelId"), BridgePayload.OptionalString(payload, "name"),
            BridgePayload.OptionalString(payload, "description"));
        return Task.FromResult<object?>(new { Item = item });
    }
}
