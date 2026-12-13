namespace Mitschnitt.Core.Settings;

/// <summary>Zeitplan der Folgen.</summary>
public sealed record ScheduleSettings
{
    /// <summary>Wochentage der Folgen (mindestens einer).</summary>
    public IReadOnlyList<DayOfWeek> Days { get; init; } = [DayOfWeek.Tuesday, DayOfWeek.Friday];

    /// <summary>Uhrzeit der fertigen Folge im Format HH:mm.</summary>
    public string Time { get; init; } = "06:00";

    /// <summary>Vorlauf in Minuten (0–240).</summary>
    public int LeadMinutes { get; init; } = 60;
}
