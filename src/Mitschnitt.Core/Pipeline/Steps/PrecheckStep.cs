using System.Text.Json;
using Mitschnitt.Core.Abstractions;
using Mitschnitt.Core.Claude;
using Mitschnitt.Core.Settings;
using Mitschnitt.Core.Storage.Repositories;

namespace Mitschnitt.Core.Pipeline.Steps;

/// <summary>
/// Schritt 0 <c>PRECHECK</c> (contracts/pipeline-schritte.md): ohne abgeschlossene Ersteinrichtung, mit ausgeschaltetem
/// Hauptschalter oder mit nicht nutzbarem Claude endet der Lauf <c>BLOCKED</c>; ein erreichtes Abo-Limit oder fehlendes
/// Netz hält ihn an. Version und Konto gehen an den Lauf. Der Überblicks-Lauf prüft Claude nicht vorab (ein Aufruf nur, wenn es
/// etwas einzuordnen gibt) und endet ohne aktiven Kanal sofort.
/// </summary>
public sealed class PrecheckStep(
    SettingsStore settings, IClaudeCheck claude, INetworkStatus network, ChannelRepository? channels = null) : IRunStep
{
    /// <summary>Ursache, wenn die Ersteinrichtung fehlt.</summary>
    public const string OnboardingMissing = "Ersteinrichtung ist noch nicht abgeschlossen – bitte zuerst den Assistenten beenden.";

    /// <summary>Ursache, wenn der Hauptschalter aus ist.</summary>
    public const string SwitchedOff = "Mitschnitt ist ausgeschaltet – Läufe finden erst nach dem Einschalten wieder statt.";

    /// <summary>Hinweis bei fehlendem Netz.</summary>
    public const string NoNetwork = "Kein Netz – der Lauf wird automatisch fortgesetzt.";

    /// <summary>Hinweis, wenn kein Kanal eingeschaltet ist.</summary>
    public const string NoChannel = "Kein Kanal ist eingeschaltet – unter „Themen“ lässt sich einer einschalten.";

    private readonly SettingsStore _settings = settings ?? throw new ArgumentNullException(nameof(settings));
    private readonly IClaudeCheck _claude = claude ?? throw new ArgumentNullException(nameof(claude));
    private readonly INetworkStatus _network = network ?? throw new ArgumentNullException(nameof(network));

    /// <inheritdoc />
    public string Name => PipelineSteps.Precheck;

    /// <inheritdoc />
    public bool AppliesTo(RunKind kind) => true;

    /// <inheritdoc />
    public async Task<StepResult> ExecuteAsync(RunStepContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        var settings = _settings.Load();
        if (!settings.OnboardingCompleted)
        {
            throw new RunBlockedException(OnboardingMissing);
        }

        if (!settings.Enabled)
        {
            throw new RunBlockedException(SwitchedOff);
        }

        if (!_network.IsAvailable)
        {
            throw new RunPauseException(RunPauseReason.NoNetwork, NoNetwork);
        }

        if (context.Run.Kind == RunKind.Overview)
        {
            if (channels?.List().Any(c => c.Active) == true)
            {
                return StepResult.Done();
            }

            context.AddNote(NoChannel);
            return StepResult.Nothing();
        }

        var check = await _claude.CheckAsync(null, cancellationToken).ConfigureAwait(false);
        context.SetClaudeInfo(check.Version, check.Profile);
        if (check.Status == nameof(ClaudeOutcomeKind.UsageLimit))
        {
            throw new RunPauseException(RunPauseReason.UsageLimit, "Nutzungslimit des Claude-Abos erreicht – der Lauf wird automatisch fortgesetzt.");
        }

        if (!check.Ok)
        {
            throw new RunBlockedException(
                check.Hint is null ? check.Message : $"{check.Message} {check.Hint}",
                check.Status == nameof(ClaudeOutcomeKind.Auth));
        }

        return StepResult.Done(JsonSerializer.Serialize(new { version = check.Version, profile = check.Profile }));
    }
}
