using System.Text.Json;
using Mitschnitt.Core.Bridge;
using Mitschnitt.Core.Channels;

namespace Mitschnitt.Host.Handlers;

/// <summary>
/// Bridge-Anfrage <c>channels.update</c> <c>{id, name, perspective, minScore, freshnessDays, maxOverviewItems, maxBriefs, searchEnabled}</c>:
/// ändert einen Themenkanal; fehlende oder leere Zahlen heißen allgemeine Einstellung.
/// </summary>
public sealed class ChannelsUpdateHandler(ChannelCatalog catalog) : IBridgeHandler
{
    public string Type => "channels.update";

    public Task<object?> HandleAsync(JsonElement? payload, CancellationToken cancellationToken)
    {
        var item = catalog.Update(BridgePayload.RequireId(payload), new ChannelInput
        {
            Name = BridgePayload.OptionalString(payload, "name"),
            Perspective = BridgePayload.OptionalString(payload, "perspective"),
            MinScore = BridgePayload.OptionalInt(payload, "minScore"),
            FreshnessDays = BridgePayload.OptionalInt(payload, "freshnessDays"),
            MaxOverviewItems = BridgePayload.OptionalInt(payload, "maxOverviewItems"),
            MaxBriefs = BridgePayload.OptionalInt(payload, "maxBriefs"),
            SearchEnabled = BridgePayload.OptionalBool(payload, "searchEnabled", false),
        });
        return Task.FromResult<object?>(new { Item = item });
    }
}
