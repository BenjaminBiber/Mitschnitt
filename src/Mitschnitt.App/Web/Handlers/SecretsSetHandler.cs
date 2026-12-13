using System.Text.Json;
using Mitschnitt.Core.Bridge;
using Mitschnitt.Core.Settings;

namespace Mitschnitt.App.Web.Handlers;

/// <summary>Bridge-Anfrage <c>secrets.set</c> <c>{service, value}</c>: der Wert geht nur Richtung Host.</summary>
public sealed class SecretsSetHandler(SecretsEditor editor) : IBridgeHandler
{
    public string Type => "secrets.set";

    public Task<object?> HandleAsync(JsonElement? payload, CancellationToken cancellationToken)
    {
        return Task.FromResult<object?>(editor.Set(payload));
    }
}
