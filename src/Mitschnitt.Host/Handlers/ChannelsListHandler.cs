using System.Text.Json;
using Mitschnitt.Core.Bridge;
using Mitschnitt.Core.Channels;

namespace Mitschnitt.Host.Handlers;

/// <summary>Bridge-Anfrage <c>channels.list</c>: alle Themenkanäle und die Vorlagen für neue.</summary>
public sealed class ChannelsListHandler(ChannelCatalog catalog) : IBridgeHandler
{
    public string Type => "channels.list";

    public Task<object?> HandleAsync(JsonElement? payload, CancellationToken cancellationToken) =>
        Task.FromResult<object?>(new { Items = catalog.List(), Templates = catalog.Templates() });
}
