using System.Text.Json;
using Mitschnitt.Core.Bridge;
using Mitschnitt.Core.Pipeline;
using Mitschnitt.Core.Settings;
using Mitschnitt.Core.Storage.Repositories;

namespace Mitschnitt.App.Web.Handlers;

/// <summary>
/// Bridge-Anfrage <c>run.start</c>: startet einen manuellen Lauf; <c>CONFLICT</c>, wenn schon einer aktiv ist oder die
/// Ersteinrichtung fehlt.
/// </summary>
public sealed class RunStartHandler(RunLauncher launcher, SettingsStore settings) : IBridgeHandler
{
    public string Type => "run.start";

    public Task<object?> HandleAsync(JsonElement? payload, CancellationToken cancellationToken)
    {
        if (!settings.Load().OnboardingCompleted)
        {
            throw new BridgeException(BridgeErrorCodes.Conflict, "Bitte zuerst die Ersteinrichtung abschließen.");
        }

        if (!launcher.TryStart(RunTrigger.Manual))
        {
            throw new BridgeException(BridgeErrorCodes.Conflict, "Es läuft bereits ein Lauf – bitte warten, bis er fertig ist.");
        }

        return Task.FromResult<object?>(new { Started = true });
    }
}
