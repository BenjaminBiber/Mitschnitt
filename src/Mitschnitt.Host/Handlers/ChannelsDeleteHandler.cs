using System.Text.Json;
using Mitschnitt.Core.Bridge;
using Mitschnitt.Core.Channels;

namespace Mitschnitt.Host.Handlers;

/// <summary>Bridge-Anfrage <c>channels.delete</c> <c>{id}</c>: löscht einen Themenkanal; seine Quellen und alle Folgen bleiben.</summary>
public sealed class ChannelsDeleteHandler(ChannelCatalog catalog) : IBridgeHandler
{
    public string Type => "channels.delete";

    public Task<object?> HandleAsync(JsonElement? payload, CancellationToken cancellationToken)
    {
        catalog.Delete(BridgePayload.RequireId(payload));
        return Task.FromResult<object?>(new { });
    }
}
