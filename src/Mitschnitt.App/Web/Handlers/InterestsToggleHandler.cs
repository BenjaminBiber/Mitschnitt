using System.Text.Json;
using Mitschnitt.Core.Bridge;
using Mitschnitt.Core.Interests;

namespace Mitschnitt.App.Web.Handlers;

/// <summary>Bridge-Anfrage <c>interests.toggle</c> <c>{id, selected}</c>: wählt ein Thema an oder ab.</summary>
public sealed class InterestsToggleHandler(InterestCatalog catalog) : IBridgeHandler
{
    public string Type => "interests.toggle";

    public Task<object?> HandleAsync(JsonElement? payload, CancellationToken cancellationToken)
    {
        var item = catalog.SetSelected(BridgePayload.RequireId(payload), BridgePayload.RequireBool(payload, "selected"));
        return Task.FromResult<object?>(new { Item = item });
    }
}
