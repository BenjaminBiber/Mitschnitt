using System.Text.Json;
using Mitschnitt.Core.Bridge;
using Mitschnitt.Core.Channels;

namespace Mitschnitt.Host.Handlers;

/// <summary>Bridge-Anfrage <c>channels.setActive</c> <c>{id, active}</c>: pausiert einen Themenkanal oder setzt ihn fort.</summary>
public sealed class ChannelsSetActiveHandler(ChannelCatalog catalog) : IBridgeHandler
{
    public string Type => "channels.setActive";

    public Task<object?> HandleAsync(JsonElement? payload, CancellationToken cancellationToken) =>
        Task.FromResult<object?>(new { Item = catalog.SetActive(BridgePayload.RequireId(payload), BridgePayload.RequireBool(payload, "active")) });
}
