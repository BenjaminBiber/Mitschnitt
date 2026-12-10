using System.Text.Json;
using NewsPlug.Core.Bridge;
using NewsPlug.Core.Settings;

namespace NewsPlug.App.Web.Handlers;

/// <summary>Bridge-Anfrage <c>secrets.clear</c> <c>{service}</c>: entfernt den hinterlegten Wert.</summary>
public sealed class SecretsClearHandler(SecretsEditor editor) : IBridgeHandler
{
    public string Type => "secrets.clear";

    public Task<object?> HandleAsync(JsonElement? payload, CancellationToken cancellationToken)
    {
        return Task.FromResult<object?>(editor.Clear(payload));
    }
}
