using System.Globalization;
using Mitschnitt.Core.Abstractions;
using Mitschnitt.Core.Storage.Repositories;
using Mitschnitt.Core.Usage;

namespace Mitschnitt.Core.Pipeline;

/// <summary>
/// Texte der Benachrichtigungen zu Lauf und Limits (contracts/ui-contract.md › Benachrichtigungen). Folge fertig, Flaute und
/// Teilweise meldet <see cref="Steps.FinalizeStep"/>; Fehler, Pause und Anmeldung der Orchestrator, die 80-%-Warnung
/// <see cref="UsageWarningNotifier"/>.
/// </summary>
public static class RunNotifications
{
    /// <summary>Text bei Pause wegen Abo-Limit.</summary>
    public const string UsageLimitPaused = "Claude-Limit erreicht – Lauf pausiert und setzt automatisch fort";

    /// <summary>Text bei Pause ohne Netz.</summary>
    public const string NoNetworkPaused = "Kein Netz – Lauf pausiert und setzt nach der Verbindung automatisch fort";

    /// <summary>Route der Einstellungen › Claude.</summary>
    public const string ClaudeSettingsRoute = "/settings/claude";

    /// <summary>Route des Bereichs „Verbrauch“.</summary>
    public const string UsageRoute = "/usage";

    // Schritte als Hauptwort für „Lauf abgebrochen: <Schritt> – <Ursache>“.
    private static readonly Dictionary<string, string> _stepNames = new()
    {
        [PipelineSteps.Precheck] = "Vorprüfung",
        [PipelineSteps.CollectDirect] = "Sammeln",
        [PipelineSteps.CollectWeb] = "Websuche",
        [PipelineSteps.CollectXApi] = "X-API",
        [PipelineSteps.Merge] = "Zusammenführen",
        [PipelineSteps.Prefilter] = "Vorbewertung",
        [PipelineSteps.Select] = "Themenwahl",
        [PipelineSteps.Analyze] = "Analyse",
        [PipelineSteps.Suggest] = "Einsatzvorschläge",
        [PipelineSteps.Script] = "Skript",
        [PipelineSteps.Speech] = "Vertonung",
        [PipelineSteps.Finalize] = "Abschluss",
    };

    /// <summary>Route der Laufansicht in der Übersicht.</summary>
    public static string RunRoute(long runId) => $"/overview/run/{runId.ToString(CultureInfo.InvariantCulture)}";

    /// <summary>Schritt als Hauptwort, z. B. „Analyse“; Unbekanntes bleibt wie es ist.</summary>
    public static string StepName(string step) => _stepNames.GetValueOrDefault(step, step);

    /// <summary>„Lauf abgebrochen: &lt;Schritt&gt; – &lt;Ursache&gt;“; ohne Schritt nur die Ursache.</summary>
    public static Notification Failed(long runId, string? step, string cause)
    {
        var where = string.IsNullOrEmpty(step) ? string.Empty : $"{StepName(step)} – ";
        return new Notification("Lauf abgebrochen", $"Lauf abgebrochen: {where}{cause.Trim()}", RunRoute(runId), IsError: true);
    }

    /// <summary>Pause wegen Abo-Limit oder fehlendem Netz.</summary>
    public static Notification Paused(long runId, RunPauseReason reason) => new(
        "Lauf pausiert",
        reason == RunPauseReason.NoNetwork ? NoNetworkPaused : UsageLimitPaused,
        RunRoute(runId));

    /// <summary>
    /// Lauf blockiert: bei fehlender Anmeldung „Claude-Konto &lt;Profil&gt; ist nicht angemeldet“ mit Ziel Einstellungen › Claude,
    /// sonst die Ursache mit Ziel Lauf.
    /// </summary>
    public static Notification Blocked(long runId, string cause, bool loginRequired, string? profile)
    {
        if (loginRequired)
        {
            var account = string.IsNullOrWhiteSpace(profile) ? "standard" : profile;
            return new Notification("Anmeldung nötig", $"Claude-Konto {account} ist nicht angemeldet", ClaudeSettingsRoute, IsError: true);
        }

        return new Notification("Lauf blockiert", $"Lauf nicht möglich: {cause.Trim()}", RunRoute(runId), IsError: true);
    }

    /// <summary>„ElevenLabs: 82 % des Monatslimits verbraucht“.</summary>
    public static Notification UsageWarning(UsageStatus status)
    {
        ArgumentNullException.ThrowIfNull(status);
        var payload = UsageWarningPayload.From(status);
        // Gleiche Namen wie SERVICE_LABELS in js/usage-format.js.
        var service = status.Service == UsageService.Elevenlabs ? "ElevenLabs" : "X (API)";
        return new Notification(
            "Limit fast erreicht",
            $"{service}: {payload.Percent.ToString(CultureInfo.InvariantCulture)} % des Monatslimits verbraucht",
            UsageRoute);
    }
}
