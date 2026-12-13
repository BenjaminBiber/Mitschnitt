using System.Globalization;
using Mitschnitt.Core.Pipeline;
using Mitschnitt.Core.Settings;
using Mitschnitt.Core.Storage.Repositories;

namespace Mitschnitt.Core.Scheduling;

/// <summary>
/// Zeitplan nach research R11: Termine aus Wochentagen und Uhrzeit in Ortszeit, Start mit Vorlauf vor dem Termin,
/// genau ein Nachhol-Lauf für den jüngsten verpassten Termin (FR-034) und das Sammelfenster eines geplanten Laufs.
/// </summary>
public sealed class ScheduleCalculator
{
    private readonly TimeProvider _time;
    private readonly TimeZoneInfo _zone;

    /// <summary>Erstellt den Rechner; ohne <paramref name="zone"/> gilt die Zeitzone von <paramref name="time"/>.</summary>
    public ScheduleCalculator(TimeProvider time, TimeZoneInfo? zone = null)
    {
        _time = time ?? throw new ArgumentNullException(nameof(time));
        _zone = zone ?? time.LocalTimeZone;
    }

    /// <summary>Der erste Termin echt nach <paramref name="after"/>.</summary>
    public DateTimeOffset NextOccurrence(ScheduleSettings schedule, DateTimeOffset after) =>
        Occurrences(schedule, after).Where(o => o > after).Min();

    /// <summary>Der jüngste Termin bis einschließlich <paramref name="atOrBefore"/> innerhalb der letzten acht Tage.</summary>
    public DateTimeOffset? LatestOccurrence(ScheduleSettings schedule, DateTimeOffset atOrBefore) =>
        Occurrences(schedule, atOrBefore).Where(o => o <= atOrBefore).Select(o => (DateTimeOffset?)o).Max();

    /// <summary>Nächster Startzeitpunkt eines geplanten Laufs (Termin minus Vorlauf), echt nach jetzt.</summary>
    public DateTimeOffset NextStart(ScheduleSettings schedule)
    {
        var lead = Lead(schedule);
        return NextOccurrence(schedule, _time.GetUtcNow() + lead) - lead;
    }

    /// <summary>Der jüngste Termin, dessen Start (Termin minus Vorlauf) erreicht ist.</summary>
    public DateTimeOffset? DueOccurrence(ScheduleSettings schedule) =>
        LatestOccurrence(schedule, _time.GetUtcNow() + Lead(schedule));

    /// <summary>
    /// Entscheidet, ob jetzt ein geplanter Lauf startet. Nur der jüngste fällige Termin zählt; gehört zu ihm schon ein
    /// Lauf, passiert nichts. Vor dem Termin ist der Lauf <see cref="RunTrigger.Scheduled"/>, danach <see cref="RunTrigger.CatchUp"/>.
    /// </summary>
    /// <param name="settings">Einstellungen; ohne Hauptschalter startet nichts.</param>
    /// <param name="lastScheduledFor">Jüngster Termin, für den schon ein Lauf angelegt wurde.</param>
    /// <param name="lastRunEnd">Ende des letzten Laufs für das Sammelfenster.</param>
    public RunRequest? Plan(AppSettings settings, DateTimeOffset? lastScheduledFor, DateTimeOffset? lastRunEnd)
    {
        ArgumentNullException.ThrowIfNull(settings);
        if (!settings.Enabled || DueOccurrence(settings.Schedule) is not { } due)
        {
            return null;
        }

        if (lastScheduledFor is { } last && last >= due)
        {
            return null;
        }

        var now = _time.GetUtcNow();
        return new RunRequest
        {
            Trigger = now < due ? RunTrigger.Scheduled : RunTrigger.CatchUp,
            ScheduledFor = due,
            CollectSince = CollectSince(lastRunEnd, now, settings.FreshnessDays),
        };
    }

    /// <summary>Sammelfenster: vom Ende des letzten Laufs bis jetzt, höchstens <paramref name="freshnessDays"/> Tage zurück.</summary>
    public static DateTimeOffset CollectSince(DateTimeOffset? lastRunEnd, DateTimeOffset now, int freshnessDays)
    {
        var earliest = now.AddDays(-freshnessDays);
        return lastRunEnd is { } end && end > earliest && end <= now ? end : earliest;
    }

    private static TimeSpan Lead(ScheduleSettings schedule) => TimeSpan.FromMinutes(schedule.LeadMinutes);

    private IEnumerable<DateTimeOffset> Occurrences(ScheduleSettings schedule, DateTimeOffset around)
    {
        ArgumentNullException.ThrowIfNull(schedule);
        var timeOfDay = TimeOnly.ParseExact(schedule.Time, "HH:mm", CultureInfo.InvariantCulture);
        var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(around, _zone).DateTime);
        for (var offset = -8; offset <= 8; offset++)
        {
            var date = today.AddDays(offset);
            if (schedule.Days.Contains(date.DayOfWeek))
            {
                yield return ToInstant(date.ToDateTime(timeOfDay));
            }
        }
    }

    private DateTimeOffset ToInstant(DateTime local)
    {
        // Fällt die Uhrzeit in die Lücke der Zeitumstellung, gilt die erste gültige Zeit danach.
        while (_zone.IsInvalidTime(local))
        {
            local = local.AddMinutes(30);
        }

        // Doppelte Uhrzeit bei der Rückstellung: die frühere (Sommerzeit-)Variante.
        var offset = _zone.IsAmbiguousTime(local) ? _zone.GetAmbiguousTimeOffsets(local).Max() : _zone.GetUtcOffset(local);
        return new DateTimeOffset(local, offset).ToUniversalTime();
    }
}
