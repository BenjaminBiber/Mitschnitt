using System.Text.Json;
using Mitschnitt.Core.Bridge;
using Mitschnitt.Core.Sources;

namespace Mitschnitt.Host.Handlers;

/// <summary>Bridge-Anfrage <c>blocks.list</c>: alle Sperren der Sperrliste nach Art und Wert.</summary>
public sealed class BlocksListHandler(SourceBlockCatalog catalog) : IBridgeHandler
{
    public string Type => "blocks.list";

    public Task<object?> HandleAsync(JsonElement? payload, CancellationToken cancellationToken)
    {
        return Task.FromResult<object?>(new { Items = catalog.List() });
    }
}
