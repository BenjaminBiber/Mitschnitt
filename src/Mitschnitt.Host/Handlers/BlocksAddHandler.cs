using System.Text.Json;
using Mitschnitt.Core.Bridge;
using Mitschnitt.Core.Sources;

namespace Mitschnitt.Host.Handlers;

/// <summary>Bridge-Anfrage <c>blocks.add</c> <c>{kind, value}</c>: sperrt eine Domain oder ein Konto (Wert wird normalisiert).</summary>
public sealed class BlocksAddHandler(SourceBlockCatalog catalog) : IBridgeHandler
{
    public string Type => "blocks.add";

    public Task<object?> HandleAsync(JsonElement? payload, CancellationToken cancellationToken)
    {
        return Task.FromResult<object?>(catalog.Add(
            BridgePayload.OptionalString(payload, "kind"),
            BridgePayload.OptionalString(payload, "value")));
    }
}
