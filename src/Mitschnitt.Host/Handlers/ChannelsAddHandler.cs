using System.Text.Json;
using Mitschnitt.Core.Bridge;
using Mitschnitt.Core.Channels;

namespace Mitschnitt.Host.Handlers;

/// <summary>Bridge-Anfrage <c>channels.add</c> <c>{name, perspective?, templateKey?}</c>: legt einen Themenkanal an, frei oder aus einer Vorlage.</summary>
public sealed class ChannelsAddHandler(ChannelCatalog catalog) : IBridgeHandler
{
    public string Type => "channels.add";

    public Task<object?> HandleAsync(JsonElement? payload, CancellationToken cancellationToken)
    {
        var item = catalog.Add(BridgePayload.OptionalString(payload, "name"), BridgePayload.OptionalString(payload, "perspective"),
            BridgePayload.OptionalString(payload, "templateKey"));
        return Task.FromResult<object?>(new { Item = item });
    }
}
