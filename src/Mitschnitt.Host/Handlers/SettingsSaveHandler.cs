using System.Security;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Mitschnitt.Core.Bridge;
using Mitschnitt.Core.Settings;
using Mitschnitt.Host.Abstractions;

namespace Mitschnitt.Host.Handlers;

/// <summary>
/// Bridge-Anfrage <c>settings.save</c> <c>{…settings.json}</c>: prüft und speichert; <c>VALIDATION</c> mit allen
/// Meldungen. Danach wird der Autostart nach der gespeicherten Einstellung angepasst; scheitert das, bleibt das
/// Speichern gültig und der Fehler im Log.
/// </summary>
public sealed class SettingsSaveHandler(SettingsEditor editor, SettingsStore store, ILoginItem loginItem, ILogger<SettingsSaveHandler> logger)
    : IBridgeHandler
{
    public string Type => "settings.save";

    public Task<object?> HandleAsync(JsonElement? payload, CancellationToken cancellationToken)
    {
        var saved = editor.Save(payload);
        try
        {
            loginItem.Apply(store.Load().Autostart);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or SecurityException or InvalidOperationException)
        {
            logger.LogWarning(ex, "Autostart-Eintrag konnte nicht angepasst werden.");
        }

        return Task.FromResult<object?>(saved);
    }
}
