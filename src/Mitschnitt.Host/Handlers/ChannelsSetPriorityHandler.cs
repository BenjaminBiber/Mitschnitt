using System.Text.Json;
using Mitschnitt.Core.Bridge;
using Mitschnitt.Core.Channels;
using Mitschnitt.Core.Storage.Repositories;

namespace Mitschnitt.Host.Handlers;

/// <summary>Bridge-Anfrage <c>channels.setPriority</c> <c>{id, priority: LOW|NORMAL|HIGH}</c>.</summary>
public sealed class ChannelsSetPriorityHandler(ChannelCatalog catalog) : IBridgeHandler
{
    public string Type => "channels.setPriority";

    public Task<object?> HandleAsync(JsonElement? payload, CancellationToken cancellationToken)
    {
        var priority = BridgePayload.RequireNullableEnum<ChannelPriority>(payload, "priority")
            ?? throw new BridgeException(BridgeErrorCodes.Validation, "„priority“ fehlt.");
        return Task.FromResult<object?>(new { Item = catalog.SetPriority(BridgePayload.RequireId(payload), priority) });
    }
}
