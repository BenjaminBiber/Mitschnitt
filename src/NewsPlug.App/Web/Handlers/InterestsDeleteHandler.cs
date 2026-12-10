using System.Text.Json;
using NewsPlug.Core.Bridge;
using NewsPlug.Core.Interests;

namespace NewsPlug.App.Web.Handlers;

/// <summary>Bridge-Anfrage <c>interests.delete</c> <c>{id}</c>: löscht ein eigenes Thema.</summary>
public sealed class InterestsDeleteHandler(InterestCatalog catalog) : IBridgeHandler
{
    public string Type => "interests.delete";

    public Task<object?> HandleAsync(JsonElement? payload, CancellationToken cancellationToken)
    {
        var id = BridgePayload.RequireId(payload);
        catalog.Delete(id);
        return Task.FromResult<object?>(new { Id = id });
    }
}
