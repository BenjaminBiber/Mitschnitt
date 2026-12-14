using System.Text.Json;
using Mitschnitt.Core.Bridge;
using Mitschnitt.Core.Sources;

namespace Mitschnitt.Host.Handlers;

/// <summary>Bridge-Anfrage <c>blocks.addForSource</c> <c>{id}</c>: sperrt Subreddit, X-Konto oder Domain einer Quelle.</summary>
public sealed class BlocksAddForSourceHandler(SourceBlockCatalog catalog) : IBridgeHandler
{
    public string Type => "blocks.addForSource";

    public Task<object?> HandleAsync(JsonElement? payload, CancellationToken cancellationToken)
    {
        return Task.FromResult<object?>(catalog.AddForSource(BridgePayload.RequireId(payload)));
    }
}
