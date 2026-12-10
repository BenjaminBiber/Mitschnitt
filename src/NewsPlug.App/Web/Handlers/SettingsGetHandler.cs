using System.Text.Json;
using NewsPlug.Core.Bridge;
using NewsPlug.Core.Settings;

namespace NewsPlug.App.Web.Handlers;

/// <summary>Bridge-Anfrage <c>settings.get</c>: Einstellungen im Format von <c>settings.json</c>.</summary>
public sealed class SettingsGetHandler(SettingsEditor editor) : IBridgeHandler
{
    public string Type => "settings.get";

    public Task<object?> HandleAsync(JsonElement? payload, CancellationToken cancellationToken)
    {
        return Task.FromResult<object?>(editor.Get());
    }
}
