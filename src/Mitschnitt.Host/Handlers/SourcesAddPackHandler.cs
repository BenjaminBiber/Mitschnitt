using System.Text.Json;
using Mitschnitt.Core.Bridge;
using Mitschnitt.Core.Sources;

namespace Mitschnitt.Host.Handlers;

/// <summary>Bridge-Anfrage <c>sources.addPack</c> <c>{area}</c>: legt die noch fehlenden Quellen aus dem Paket eines Themenbereichs an.</summary>
public sealed class SourcesAddPackHandler(SourceCatalog catalog) : IBridgeHandler
{
    public string Type => "sources.addPack";

    public Task<object?> HandleAsync(JsonElement? payload, CancellationToken cancellationToken)
    {
        return Task.FromResult<object?>(new { Added = catalog.AddPack(BridgePayload.OptionalString(payload, "area")) });
    }
}
