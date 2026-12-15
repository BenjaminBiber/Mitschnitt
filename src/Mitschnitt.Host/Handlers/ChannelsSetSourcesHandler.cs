using System.Text.Json;
using Mitschnitt.Core.Bridge;
using Mitschnitt.Core.Channels;

namespace Mitschnitt.Host.Handlers;

/// <summary>Bridge-Anfrage <c>channels.setSources</c> <c>{id, sourceIds}</c>: ordnet dem Themenkanal genau diese Quellen zu.</summary>
public sealed class ChannelsSetSourcesHandler(ChannelCatalog catalog) : IBridgeHandler
{
    public string Type => "channels.setSources";

    public Task<object?> HandleAsync(JsonElement? payload, CancellationToken cancellationToken) =>
        Task.FromResult<object?>(new { Item = catalog.SetSources(BridgePayload.RequireId(payload), BridgePayload.RequireIds(payload, "sourceIds")) });
}
