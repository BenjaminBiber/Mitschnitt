namespace Mitschnitt.Core.Settings;

/// <summary>Überblick: eigener Zeitplan und Grenzen des Überblicks-Laufs.</summary>
public sealed record OverviewSettings
{
    /// <summary>Überblicks-Lauf nach Zeitplan; von Hand geht er immer.</summary>
    public bool Enabled { get; init; } = true;

    /// <summary>Wochentage (mindestens einer).</summary>
    public IReadOnlyList<DayOfWeek> Days { get; init; } =
    [
        DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday, DayOfWeek.Friday, DayOfWeek.Saturday, DayOfWeek.Sunday,
    ];

    /// <summary>Beginn im Format HH:mm, Ortszeit.</summary>
    public string Time { get; init; } = "05:00";

    /// <summary>Höchstzahl der Meldungen, die Überblicks-Läufe je Kalendertag einordnen (0–5000).</summary>
    public int MaxClassificationsPerDay { get; init; } = 300;

    /// <summary>Höchstzahl der Meldungen je Kanal im Überblick (1–50).</summary>
    public int MaxItems { get; init; } = 10;
}
