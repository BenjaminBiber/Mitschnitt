using System.Globalization;
using Mitschnitt.Core.Pipeline;

namespace Mitschnitt.Core.Tray;

/// <summary>Leitet aus <see cref="AppStatus"/> Icon-Zustand, Tooltip und Menüzustand des Trays ab (contracts/ui-contract.md › Tray).</summary>
public static class TrayPresenter
{
    private const string Name = "Mitschnitt";

    // Gleiche Texte wie STEP_LABELS in js/run-status.js.
    private static readonly Dictionary<string, string> _stepLabels = new()
    {
        [PipelineSteps.Precheck] = "Vorprüfung",
        [PipelineSteps.CollectDirect] = "Sammle Quellen",
        [PipelineSteps.CollectWeb] = "Durchsuche Reddit und X",
        [PipelineSteps.CollectXApi] = "Frage X ab",
        [PipelineSteps.Merge] = "Führe zusammen",
        [PipelineSteps.Prefilter] = "Bewerte vor",
        [PipelineSteps.Select] = "Wähle Themen",
        [PipelineSteps.Analyze] = "Analysiere",
        [PipelineSteps.Suggest] = "Suche Einsatzideen",
        [PipelineSteps.Script] = "Schreibe Skript",
        [PipelineSteps.Speech] = "Vertone",
        [PipelineSteps.Finalize] = "Schließe ab",
    };

    private static readonly CultureInfo _german = CultureInfo.GetCultureInfo("de-DE");

    /// <summary>Darstellung für den Status; Zeiten werden in <paramref name="zone"/> (Standard: Ortszeit) angezeigt.</summary>
    public static TrayPresentation From(AppStatus status, TimeZoneInfo? zone = null)
    {
        ArgumentNullException.ThrowIfNull(status);
        zone ??= TimeZoneInfo.Local;
        var hasEpisode = status.LatestEpisode is { AudioUrl: not null };

        if (status.ActiveRun is { } active)
        {
            var text = active.Kind == "OVERVIEW" ? "Überblick wird aktualisiert"
                : active.Status == "PAUSED" ? "Lauf pausiert" : $"Lauf: {ProgressText(active)}";
            return new TrayPresentation(TrayIconState.Running, $"{Name} – {text}", false, status.Enabled, hasEpisode);
        }

        var state = status.LastRun?.Status is "FAILED" or "BLOCKED" ? TrayIconState.Error
            : status.Enabled ? TrayIconState.Normal : TrayIconState.Disabled;
        string tip;
        if (state == TrayIconState.Error)
        {
            tip = $"{Name} – letzter Lauf {(status.LastRun!.Status == "BLOCKED" ? "blockiert" : "abgebrochen")}";
        }
        else if (!status.Enabled)
        {
            tip = $"{Name} – abgeschaltet";
        }
        else if (status.NextRunAt is { } next)
        {
            var local = TimeZoneInfo.ConvertTime(next, zone);
            tip = $"{Name} – nächste Folge {local.ToString("ddd HH:mm", _german).Replace(".", string.Empty, StringComparison.Ordinal)}";
        }
        else
        {
            tip = Name;
        }

        return new TrayPresentation(state, tip, true, status.Enabled, hasEpisode);
    }

    /// <summary>„Analysiere 3/6“, „Analysiere“ oder „Lauf startet“.</summary>
    public static string ProgressText(RunProgressPayload run)
    {
        ArgumentNullException.ThrowIfNull(run);
        if (string.IsNullOrEmpty(run.Step))
        {
            return "Lauf startet";
        }

        var label = _stepLabels.GetValueOrDefault(run.Step, run.Step);
        return string.IsNullOrEmpty(run.Item) ? label : $"{label} {run.Item}";
    }
}
