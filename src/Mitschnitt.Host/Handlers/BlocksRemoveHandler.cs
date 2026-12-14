using System.Text.Json;
using Mitschnitt.Core.Bridge;
using Mitschnitt.Core.Sources;

namespace Mitschnitt.Host.Handlers;

/// <summary>Bridge-Anfrage <c>blocks.remove</c> <c>{id}</c>: hebt eine Sperre auf.</summary>
public sealed class BlocksRemoveHandler(SourceBlockCatalog catalog) : IBridgeHandler
{
    public string Type => "blocks.remove";

    public Task<object?> HandleAsync(JsonElement? payload, CancellationToken cancellationToken)
    {
        var id = BridgePayload.RequireId(payload);
        catalog.Remove(id);
        return Task.FromResult<object?>(new { Id = id });
    }
}
