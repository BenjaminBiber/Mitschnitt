using System.Text.Json;
using Mitschnitt.Core.Bridge;
using Mitschnitt.Core.Pipeline;
using Mitschnitt.Core.Settings;
using Mitschnitt.Core.Storage.Repositories;

namespace Mitschnitt.Host.Handlers;

/// <summary>
/// Bridge-Anfrage <c>overview.start</c>: startet einen Überblicks-Lauf; <c>CONFLICT</c>, wenn schon ein Lauf aktiv ist oder die
/// Ersteinrichtung fehlt.
/// </summary>
public sealed class OverviewStartHandler(RunLauncher launcher, SettingsStore settings) : IBridgeHandler
{
    public string Type => "overview.start";

    public Task<object?> HandleAsync(JsonElement? payload, CancellationToken cancellationToken)
    {
        if (!settings.Load().OnboardingCompleted)
        {
            throw new BridgeException(BridgeErrorCodes.Conflict, "Bitte zuerst die Ersteinrichtung abschließen.");
        }

        if (!launcher.TryStart(RunTrigger.Manual, RunKind.Overview))
        {
            throw new BridgeException(BridgeErrorCodes.Conflict, "Es läuft bereits ein Lauf – er aktualisiert den Überblick mit.");
        }

        return Task.FromResult<object?>(new { Started = true });
    }
}
