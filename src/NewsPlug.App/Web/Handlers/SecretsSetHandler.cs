using System.Text.Json;
using NewsPlug.Core.Bridge;
using NewsPlug.Core.Settings;

namespace NewsPlug.App.Web.Handlers;

/// <summary>Bridge-Anfrage <c>secrets.set</c> <c>{service, value}</c>: der Wert geht nur Richtung Host.</summary>
public sealed class SecretsSetHandler(SecretsEditor editor) : IBridgeHandler
{
    public string Type => "secrets.set";

    public Task<object?> HandleAsync(JsonElement? payload, CancellationToken cancellationToken)
    {
        return Task.FromResult<object?>(editor.Set(payload));
    }
}
