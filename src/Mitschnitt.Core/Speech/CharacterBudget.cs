using System.Globalization;
using Mitschnitt.Core.Scheduling;
using Mitschnitt.Core.Settings;
using Mitschnitt.Core.Storage.Repositories;

namespace Mitschnitt.Core.Speech;

/// <summary>
/// Zeichenbudget einer Folge nach research.md › R8:
/// <c>total = min(maxEpisodeChars, floor(restCredits × 0,95 / restLäufe / creditsPerChar))</c>. Die Credits je Zeichen
/// werden aus den ElevenLabs-Buchungen der letzten 60 Tage gelernt (0,1–1,5, ohne Daten 0,40).
/// </summary>
public sealed class CharacterBudget
{
    /// <summary>Credits je Zeichen ohne gelernte Werte.</summary>
    public const double DefaultCreditsPerChar = 0.40;

    /// <summary>Untere Grenze der gelernten Credits je Zeichen.</summary>
    public const double MinCreditsPerChar = 0.1;

    /// <summary>Obere Grenze der gelernten Credits je Zeichen.</summary>
    public const double MaxCreditsPerChar = 1.5;

    /// <summary>Anteil des Restkontingents, der verplant wird.</summary>
    public const double Reserve = 0.95;

    /// <summary>Zeitraum, aus dem die Credits je Zeichen gelernt werden.</summary>
    public static readonly TimeSpan LearningWindow = TimeSpan.FromDays(60);

    private const string DialogueDetail = "text-to-dialogue";

    private readonly UsageLedgerRepository _ledger;
    private readonly TimeProvider _time;
    private readonly TimeZoneInfo _zone;

    /// <summary>Erstellt das Budget; ohne <paramref name="zone"/> gilt die Zeitzone von <paramref name="time"/>.</summary>
    public CharacterBudget(UsageLedgerRepository ledger, TimeProvider? time = null, TimeZoneInfo? zone = null)
    {
        _ledger = ledger ?? throw new ArgumentNullException(nameof(ledger));
        _time = time ?? TimeProvider.System;
        _zone = zone ?? _time.LocalTimeZone;
    }

    /// <summary>Die Formel aus R8, nie negativ; <paramref name="restRuns"/> zählt mindestens 1.</summary>
    public static int Total(int maxEpisodeChars, double restCredits, int restRuns, double creditsPerChar)
    {
        var perRun = Math.Max(0, restCredits) * Reserve / Math.Max(1, restRuns) / Math.Clamp(creditsPerChar, MinCreditsPerChar, MaxCreditsPerChar);
        return (int)Math.Max(0, Math.Min(maxEpisodeChars, Math.Floor(perRun)));
    }

    /// <summary>
    /// Credits je Zeichen aus Buchungspaaren von <c>text-to-dialogue</c>: Freigabe der Vormerkung (Zeichen), direkt gefolgt
    /// von der Buchung (Credits). Nur Paare ab <paramref name="since"/>; ohne Paare <see cref="DefaultCreditsPerChar"/>.
    /// </summary>
    public static double LearnCreditsPerChar(IEnumerable<UsageEntry> entries, DateTimeOffset since)
    {
        double chars = 0, credits = 0;
        UsageEntry? released = null;
        foreach (var entry in entries.OrderBy(e => e.At).ThenBy(e => e.Id))
        {
            if (entry.Kind == UsageEntryKind.Booked && released is not null && released.Detail == entry.Detail
                && entry.At >= since && released.Amount > 0)
            {
                chars += released.Amount;
                credits += entry.Amount;
            }

            released = entry.Kind == UsageEntryKind.Released && entry.Detail == DialogueDetail ? entry : null;
        }

        return chars > 0 ? Math.Clamp(credits / chars, MinCreditsPerChar, MaxCreditsPerChar) : DefaultCreditsPerChar;
    }

    /// <summary>
    /// Budget des laufenden Laufs. Ohne ElevenLabs gilt <see cref="AppSettings.MaxEpisodeChars"/>; sonst zählen das
    /// Restkontingent des Monats und die Läufe bis Monatsende (dieser plus die geplanten Termine).
    /// </summary>
    public int ForRun(AppSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        if (settings.Speech.Provider != SpeechProvider.Elevenlabs)
        {
            return settings.MaxEpisodeChars;
        }

        var now = _time.GetUtcNow();
        var local = TimeZoneInfo.ConvertTime(now, _zone);
        var month = local.ToString("yyyy-MM", CultureInfo.InvariantCulture);
        var rest = settings.Limits.ElevenLabsCreditsPerMonth - _ledger.MonthlyUsage(UsageService.Elevenlabs, month);

        var entries = new List<UsageEntry>();
        for (var m = local.AddDays(-LearningWindow.TotalDays); m <= local; m = m.AddMonths(1))
        {
            entries.AddRange(_ledger.List(UsageService.Elevenlabs, m.ToString("yyyy-MM", CultureInfo.InvariantCulture)));
        }

        if (!entries.Any(e => e.Month == month))
        {
            entries.AddRange(_ledger.List(UsageService.Elevenlabs, month));
        }

        var creditsPerChar = LearnCreditsPerChar(entries.DistinctBy(e => e.Id), now - LearningWindow);
        return Total(settings.MaxEpisodeChars, rest, RestRuns(settings.Schedule, now, local), creditsPerChar);
    }

    private int RestRuns(ScheduleSettings schedule, DateTimeOffset now, DateTimeOffset local)
    {
        if (schedule.Days.Count == 0)
        {
            return 1;
        }

        var calculator = new ScheduleCalculator(_time, _zone);
        var runs = 1;
        for (var next = calculator.NextOccurrence(schedule, now);
             TimeZoneInfo.ConvertTime(next, _zone) is var l && l.Year == local.Year && l.Month == local.Month;
             next = calculator.NextOccurrence(schedule, next))
        {
            runs++;
        }

        return runs;
    }
}
