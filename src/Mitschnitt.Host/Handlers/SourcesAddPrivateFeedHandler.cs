using System.Text.Json;
using Mitschnitt.Core.Bridge;
using Mitschnitt.Core.Sources;

namespace Mitschnitt.Host.Handlers;

/// <summary>
/// Bridge-Anfrage <c>sources.addPrivateFeed</c> <c>{url, label, channelIds?}</c>: legt einen privaten Feed (bezahlter Newsletter) an.
/// Die Adresse geht nur Richtung Host und landet im Schlüsselspeicher; die Antwort enthält sie nicht.
/// </summary>
public sealed class SourcesAddPrivateFeedHandler(SourceCatalog catalog) : IBridgeHandler
{
    /// <summary>Höchstlänge der Adresse.</summary>
    public const int MaxUrlLength = 2048;

    public string Type => "sources.addPrivateFeed";

    public async Task<object?> HandleAsync(JsonElement? payload, CancellationToken cancellationToken)
    {
        var url = BridgePayload.RequireString(payload, "url", MaxUrlLength);
        var label = BridgePayload.OptionalString(payload, "label");
        return await catalog.AddPrivateFeedAsync(url, label, cancellationToken, BridgePayload.OptionalIds(payload, "channelIds")).ConfigureAwait(false);
    }
}
