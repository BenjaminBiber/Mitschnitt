using System.Text.Json;
using Mitschnitt.Core.Bridge;
using Mitschnitt.Core.Interests;

namespace Mitschnitt.App.Web.Handlers;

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
