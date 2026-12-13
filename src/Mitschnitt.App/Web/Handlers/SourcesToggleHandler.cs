using System.Text.Json;
using Mitschnitt.Core.Bridge;
using Mitschnitt.Core.Sources;

namespace Mitschnitt.App.Web.Handlers;

/// <summary>Bridge-Anfrage <c>sources.toggle</c> <c>{id, enabled}</c>: schaltet eine Quelle an oder aus.</summary>
public sealed class SourcesToggleHandler(SourceCatalog catalog) : IBridgeHandler
{
    public string Type => "sources.toggle";

    public Task<object?> HandleAsync(JsonElement? payload, CancellationToken cancellationToken)
    {
        var id = BridgePayload.RequireId(payload);
        return Task.FromResult<object?>(catalog.SetEnabled(id, BridgePayload.RequireBool(payload, "enabled")));
    }
}
