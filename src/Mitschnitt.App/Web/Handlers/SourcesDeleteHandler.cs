using System.Text.Json;
using Mitschnitt.Core.Bridge;
using Mitschnitt.Core.Sources;

namespace Mitschnitt.App.Web.Handlers;

/// <summary>Bridge-Anfrage <c>sources.delete</c> <c>{id}</c>: löscht eine Quelle; ihre Fundstücke bleiben erhalten.</summary>
public sealed class SourcesDeleteHandler(SourceCatalog catalog) : IBridgeHandler
{
    public string Type => "sources.delete";

    public Task<object?> HandleAsync(JsonElement? payload, CancellationToken cancellationToken)
    {
        var id = BridgePayload.RequireId(payload);
        catalog.Delete(id);
        return Task.FromResult<object?>(new { Id = id });
    }
}
