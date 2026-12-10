using System.Text.Json;
using NewsPlug.Core.Claude;
using NewsPlug.Core.Settings;

namespace NewsPlug.Core.Pipeline.Steps;

/// <summary>
/// Schritt 0 <c>PRECHECK</c> (contracts/pipeline-schritte.md): ohne abgeschlossene Ersteinrichtung oder mit nicht nutzbarem
/// Claude endet der Lauf <c>BLOCKED</c>; ein erreichtes Abo-Limit hält ihn an. Version und Konto gehen an den Lauf.
/// </summary>
public sealed class PrecheckStep(SettingsStore settings, IClaudeCheck claude) : IRunStep
{
    /// <summary>Ursache, wenn die Ersteinrichtung fehlt.</summary>
    public const string OnboardingMissing = "Ersteinrichtung ist noch nicht abgeschlossen – bitte zuerst den Assistenten beenden.";

    private readonly SettingsStore _settings = settings ?? throw new ArgumentNullException(nameof(settings));
    private readonly IClaudeCheck _claude = claude ?? throw new ArgumentNullException(nameof(claude));

    /// <inheritdoc />
    public string Name => PipelineSteps.Precheck;

    /// <inheritdoc />
    public async Task<StepResult> ExecuteAsync(RunStepContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (!_settings.Load().OnboardingCompleted)
        {
            throw new RunBlockedException(OnboardingMissing);
        }

        var check = await _claude.CheckAsync(null, cancellationToken).ConfigureAwait(false);
        context.SetClaudeInfo(check.Version, check.Profile);
        if (check.Status == nameof(ClaudeOutcomeKind.UsageLimit))
        {
            throw new RunPauseException(RunPauseReason.UsageLimit, "Nutzungslimit des Claude-Abos erreicht – der Lauf wird automatisch fortgesetzt.");
        }

        if (!check.Ok)
        {
            throw new RunBlockedException(check.Hint is null ? check.Message : $"{check.Message} {check.Hint}");
        }

        return StepResult.Done(JsonSerializer.Serialize(new { version = check.Version, profile = check.Profile }));
    }
}
