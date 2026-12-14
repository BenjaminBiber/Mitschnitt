using System.Text.Json;
using Mitschnitt.Core.Bridge;
using Mitschnitt.Core.Sources;

namespace Mitschnitt.Host.Handlers;

/// <summary>
/// Bridge-Anfrage <c>sources.replacePrivateFeed</c> <c>{id, url}</c>: ersetzt die Adresse eines privaten Feeds. Die
/// Adresse geht nur Richtung Host; die Antwort enthält sie nicht.
/// </summary>
public sealed class SourcesReplacePrivateFeedHandler(SourceCatalog catalog) : IBridgeHandler
{
    public string Type => "sources.replacePrivateFeed";

    public async Task<object?> HandleAsync(JsonElement? payload, CancellationToken cancellationToken)
    {
        var id = BridgePayload.RequireId(payload);
        var url = BridgePayload.RequireString(payload, "url", SourcesAddPrivateFeedHandler.MaxUrlLength);
        return await catalog.ReplacePrivateFeedAsync(id, url, cancellationToken).ConfigureAwait(false);
    }
}
