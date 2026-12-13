using System.Text.Json;
using Mitschnitt.Core.Bridge;
using Mitschnitt.Core.Tips;

namespace Mitschnitt.App.Web.Handlers;

/// <summary>Bridge-Anfrage <c>tips.delete</c> <c>{id}</c>: löscht einen offenen Tipp.</summary>
public sealed class TipsDeleteHandler(TipService service) : IBridgeHandler
{
    public string Type => "tips.delete";

    public Task<object?> HandleAsync(JsonElement? payload, CancellationToken cancellationToken)
    {
        var id = BridgePayload.RequireId(payload);
        service.Delete(id);
        return Task.FromResult<object?>(new { Id = id });
    }
}
