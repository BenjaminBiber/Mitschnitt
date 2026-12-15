using System.Text.Json;
using Mitschnitt.Core.Bridge;
using Mitschnitt.Core.Sources;

namespace Mitschnitt.Host.Handlers;

/// <summary>Bridge-Anfrage <c>sources.setChannels</c> <c>{id, channelIds}</c>: ordnet eine Quelle genau diesen Kanälen zu; leer heißt für alle.</summary>
public sealed class SourcesSetChannelsHandler(SourceCatalog catalog) : IBridgeHandler
{
    public string Type => "sources.setChannels";

    public Task<object?> HandleAsync(JsonElement? payload, CancellationToken cancellationToken) =>
        Task.FromResult<object?>(catalog.SetChannels(BridgePayload.RequireId(payload), BridgePayload.RequireIds(payload, "channelIds")));
}
