using System.Text.Json;
using Mitschnitt.Core.Bridge;
using Mitschnitt.Core.Tips;

namespace Mitschnitt.App.Web.Handlers;

/// <summary>Bridge-Anfrage <c>tips.add</c> <c>{url, note?}</c>: legt einen offenen Tipp an (ungültige Adresse → <c>VALIDATION</c>).</summary>
public sealed class TipsAddHandler(TipService service) : IBridgeHandler
{
    public string Type => "tips.add";

    public Task<object?> HandleAsync(JsonElement? payload, CancellationToken cancellationToken)
    {
        var item = service.Add(BridgePayload.OptionalString(payload, "url"), BridgePayload.OptionalString(payload, "note"));
        return Task.FromResult<object?>(new { Item = TipsListHandler.ToView(item) });
    }
}
