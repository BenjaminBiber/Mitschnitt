using System.Text.Json;
using Mitschnitt.Core.Bridge;
using Mitschnitt.Core.Pipeline;
using Mitschnitt.Core.Settings;

namespace Mitschnitt.App.Web.Handlers;

/// <summary>
/// Bridge-Anfrage <c>run.retry</c> („Lauf erneut anstoßen“): ein pausierter Lauf versucht es sofort wieder, sonst startet nach
/// einem abgebrochenen oder blockierten Lauf ein neuer manueller Lauf. <c>CONFLICT</c>, solange ein Lauf arbeitet oder die
/// Ersteinrichtung fehlt.
/// </summary>
public sealed class RunRetryHandler(RunLauncher launcher, SettingsStore settings) : IBridgeHandler
{
    public string Type => "run.retry";

    public Task<object?> HandleAsync(JsonElement? payload, CancellationToken cancellationToken)
    {
        if (!settings.Load().OnboardingCompleted)
        {
            throw new BridgeException(BridgeErrorCodes.Conflict, "Bitte zuerst die Ersteinrichtung abschließen.");
        }

        return launcher.TryRetry() switch
        {
            RunRetryResult.Resumed => Task.FromResult<object?>(new { Result = "resumed" }),
            RunRetryResult.Started => Task.FromResult<object?>(new { Result = "started" }),
            _ => throw new BridgeException(BridgeErrorCodes.Conflict, "Der Lauf arbeitet gerade – bitte warten, bis er fertig ist."),
        };
    }
}
