using System.Text.Json;
using NewsPlug.Core.Bridge;
using NewsPlug.Core.Settings;

namespace NewsPlug.App.Web.Handlers;

/// <summary>Bridge-Anfrage <c>settings.save</c> <c>{…settings.json}</c>: prüft und speichert; <c>VALIDATION</c> mit allen Meldungen.</summary>
public sealed class SettingsSaveHandler(SettingsEditor editor) : IBridgeHandler
{
    public string Type => "settings.save";

    public Task<object?> HandleAsync(JsonElement? payload, CancellationToken cancellationToken)
    {
        return Task.FromResult<object?>(editor.Save(payload));
    }
}
