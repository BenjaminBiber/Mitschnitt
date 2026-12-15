using System.Text.RegularExpressions;

namespace Mitschnitt.Core.Settings;

/// <summary>Prüft Einstellungen nach data-model.md › Einstellungen und contracts/settings.schema.json.</summary>
public sealed partial class SettingsValidator
{
    private readonly Func<string, bool> _directoryExists;

    /// <summary>Erzeugt den Validator; <paramref name="directoryExists"/> ersetzt in Tests das Dateisystem.</summary>
    public SettingsValidator(Func<string, bool>? directoryExists = null)
    {
        _directoryExists = directoryExists ?? Directory.Exists;
    }

    /// <summary>Liefert die Fehlermeldungen (deutsch); leer heißt gültig.</summary>
    public IReadOnlyList<string> Validate(AppSettings settings)
    {
        var errors = new List<string>();
        var schedule = settings.Schedule;

        if (schedule.Days.Count == 0)
        {
            errors.Add("Mindestens ein Wochentag muss gewählt sein.");
        }
        else if (schedule.Days.Distinct().Count() != schedule.Days.Count)
        {
            errors.Add("Wochentage dürfen nicht doppelt vorkommen.");
        }

        if (!TimePattern().IsMatch(schedule.Time))
        {
            errors.Add("Die Uhrzeit muss im Format HH:mm angegeben sein.");
        }

        Range(errors, schedule.LeadMinutes, 0, 240, "Der Vorlauf");
        Range(errors, settings.FreshnessDays, 1, 30, "Das Höchstalter in Tagen");
        Range(errors, settings.MaxTopics, 1, 10, "Die Zahl der Themen");
        Range(errors, settings.ShowcaseSlots, 0, 10, "Die Zahl der Projekt-Plätze");
        if (settings.ShowcaseSlots > settings.MaxTopics)
        {
            errors.Add("Die Zahl der Projekt-Plätze darf die Zahl der Themen nicht übersteigen.");
        }

        Range(errors, settings.MinScore, 0, 100, "Die Mindestpunktzahl");
        Range(errors, settings.MaxBriefs, 0, 10, "Die Zahl der Kurzmeldungen je Kanal");
        ValidateOverview(errors, settings.Overview);
        Range(errors, settings.MaxDialogueSeconds, 60, 1200, "Die Dialoglänge in Sekunden");
        Range(errors, settings.MaxClosingSeconds, 0, 180, "Die Abschlusslänge in Sekunden");
        Range(errors, settings.MaxEpisodeChars, 500, 20000, "Die Zeichenzahl der Folge");

        if (settings.Limits.ElevenLabsCreditsPerMonth < 0)
        {
            errors.Add("Die ElevenLabs-Credits dürfen nicht negativ sein.");
        }

        if (settings.Limits.XUsdPerMonth < 0)
        {
            errors.Add("Das X-Budget darf nicht negativ sein.");
        }

        Range(errors, settings.Limits.WarnAtPercent, 1, 100, "Die Warnschwelle in Prozent");
        Range(errors, settings.XApi.MaxPostsPerSource, 5, 100, "Die Posts je Quelle");
        Range(errors, settings.XApi.MaxPostsPerRun, 5, 1000, "Die Posts je Lauf");

        var models = settings.Models;
        if (new[] { models.Prefilter, models.WebSearch, models.Analyze, models.Suggest, models.Brief, models.Script }.Any(string.IsNullOrWhiteSpace))
        {
            errors.Add("Für jeden Schritt muss ein Modell angegeben sein.");
        }

        if (settings.Speech.Provider == SpeechProvider.Elevenlabs
            && (string.IsNullOrWhiteSpace(settings.Speech.VoiceA) || string.IsNullOrWhiteSpace(settings.Speech.VoiceB)))
        {
            errors.Add("Für ElevenLabs müssen beide Stimmen angegeben sein.");
        }

        if (!string.IsNullOrWhiteSpace(settings.OutputFolder) && !_directoryExists(settings.OutputFolder))
        {
            errors.Add("Der Ausgabeordner existiert nicht.");
        }

        if (settings.Telegram.Enabled && !settings.Telegram.SendAudio && !settings.Telegram.SendReport)
        {
            errors.Add("Für Telegram muss Audio oder Bericht gewählt sein.");
        }

        return errors;
    }

    private static void ValidateOverview(List<string> errors, OverviewSettings overview)
    {
        if (overview.Days.Count == 0)
        {
            errors.Add("Für den Überblick muss mindestens ein Wochentag gewählt sein.");
        }
        else if (overview.Days.Distinct().Count() != overview.Days.Count)
        {
            errors.Add("Die Wochentage des Überblicks dürfen nicht doppelt vorkommen.");
        }

        if (!TimePattern().IsMatch(overview.Time))
        {
            errors.Add("Die Uhrzeit des Überblicks muss im Format HH:mm angegeben sein.");
        }

        Range(errors, overview.MaxClassificationsPerDay, 0, 5000, "Die Tagesobergrenze der Einordnungen");
        Range(errors, overview.MaxItems, 1, 50, "Die Zahl der Meldungen je Kanal im Überblick");
    }

    private static void Range(List<string> errors, int value, int min, int max, string label)
    {
        if (value < min || value > max)
        {
            errors.Add($"{label} muss zwischen {min} und {max} liegen.");
        }
    }

    [GeneratedRegex("^([01][0-9]|2[0-3]):[0-5][0-9]$")]
    private static partial Regex TimePattern();
}
