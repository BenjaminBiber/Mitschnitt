using Microsoft.Extensions.Time.Testing;
using Mitschnitt.Core.Scheduling;
using Mitschnitt.Core.Settings;
using Mitschnitt.Core.Storage.Repositories;

namespace Mitschnitt.Core.Tests.Scheduling;

public sealed class ScheduleCalculatorTests
{
    private static readonly TimeZoneInfo Berlin = TimeZoneInfo.FindSystemTimeZoneById("Europe/Berlin");
    private static readonly ScheduleSettings Default = new();

    private readonly FakeTimeProvider _time = new(Utc(2026, 3, 23, 12, 0));

    private ScheduleCalculator Calculator => new(_time, Berlin);

    private static DateTimeOffset Utc(int year, int month, int day, int hour, int minute) =>
        new(year, month, day, hour, minute, 0, TimeSpan.Zero);

    [Fact]
    public void Naechster_Termin_ist_Dienstag_6_Uhr_Ortszeit()
    {
        // Montag, 23.03.2026: Dienstag 06:00 MEZ = 05:00 UTC.
        Assert.Equal(Utc(2026, 3, 24, 5, 0), Calculator.NextOccurrence(Default, _time.GetUtcNow()));
    }

    [Fact]
    public void Nach_der_Sommerzeitumstellung_verschiebt_sich_der_Termin_in_UTC()
    {
        // Freitag 27.03. 06:00 MEZ = 05:00 UTC; Dienstag 31.03. 06:00 MESZ = 04:00 UTC.
        Assert.Equal(Utc(2026, 3, 27, 5, 0), Calculator.NextOccurrence(Default, Utc(2026, 3, 24, 5, 0)));
        Assert.Equal(Utc(2026, 3, 31, 4, 0), Calculator.NextOccurrence(Default, Utc(2026, 3, 27, 5, 0)));
    }

    [Fact]
    public void Uhrzeit_in_der_Umstellungsluecke_gilt_als_erste_gueltige_Zeit()
    {
        var schedule = new ScheduleSettings { Days = [DayOfWeek.Sunday], Time = "02:30", LeadMinutes = 0 };
        // 29.03.2026 02:30 gibt es nicht; 03:00 MESZ = 01:00 UTC.
        Assert.Equal(Utc(2026, 3, 29, 1, 0), Calculator.NextOccurrence(schedule, Utc(2026, 3, 28, 0, 0)));
    }

    [Fact]
    public void Doppelte_Uhrzeit_bei_der_Rueckstellung_gilt_einmal_in_Sommerzeit()
    {
        var schedule = new ScheduleSettings { Days = [DayOfWeek.Sunday], Time = "02:30", LeadMinutes = 0 };
        // 25.10.2026 02:30 MESZ = 00:30 UTC.
        Assert.Equal(Utc(2026, 10, 25, 0, 30), Calculator.NextOccurrence(schedule, Utc(2026, 10, 24, 0, 0)));
        Assert.Equal(Utc(2026, 11, 1, 1, 30), Calculator.NextOccurrence(schedule, Utc(2026, 10, 25, 0, 30)));
    }

    [Fact]
    public void Start_liegt_den_Vorlauf_vor_dem_Termin()
    {
        Assert.Equal(Utc(2026, 3, 24, 4, 0), Calculator.NextStart(Default));

        _time.SetUtcNow(Utc(2026, 3, 24, 4, 30));
        Assert.Equal(Utc(2026, 3, 27, 4, 0), Calculator.NextStart(Default with { LeadMinutes = 60 }));
        Assert.Equal(Utc(2026, 3, 27, 3, 0), Calculator.NextStart(Default with { LeadMinutes = 120 }));
    }

    [Fact]
    public void Vor_dem_Vorlauf_ist_nichts_faellig()
    {
        _time.SetUtcNow(Utc(2026, 3, 24, 3, 59));
        Assert.Null(Calculator.Plan(new AppSettings(), lastScheduledFor: Utc(2026, 3, 20, 5, 0), lastRunEnd: null));
    }

    [Fact]
    public void Im_Vorlauf_startet_ein_geplanter_Lauf()
    {
        _time.SetUtcNow(Utc(2026, 3, 24, 4, 0));
        var request = Calculator.Plan(new AppSettings(), lastScheduledFor: Utc(2026, 3, 20, 5, 0), lastRunEnd: Utc(2026, 3, 20, 4, 40));

        Assert.NotNull(request);
        Assert.Equal(RunTrigger.Scheduled, request.Trigger);
        Assert.Equal(Utc(2026, 3, 24, 5, 0), request.ScheduledFor);
        Assert.Equal(Utc(2026, 3, 20, 4, 40), request.CollectSince);
    }

    [Fact]
    public void Gehoert_zum_Termin_schon_ein_Lauf_startet_nichts()
    {
        _time.SetUtcNow(Utc(2026, 3, 24, 4, 1));
        Assert.Null(Calculator.Plan(new AppSettings(), lastScheduledFor: Utc(2026, 3, 24, 5, 0), lastRunEnd: null));
    }

    [Fact]
    public void Mehrere_verpasste_Termine_ergeben_genau_einen_Nachhol_Lauf_fuer_den_juengsten()
    {
        // Letzter Lauf zum 13.03.; verpasst: 17.03., 20.03., 24.03.; jetzt Mittwoch 25.03.
        _time.SetUtcNow(Utc(2026, 3, 25, 9, 0));
        var request = Calculator.Plan(new AppSettings(), lastScheduledFor: Utc(2026, 3, 13, 5, 0), lastRunEnd: Utc(2026, 3, 13, 4, 50));

        Assert.NotNull(request);
        Assert.Equal(RunTrigger.CatchUp, request.Trigger);
        Assert.Equal(Utc(2026, 3, 24, 5, 0), request.ScheduledFor);
        // Sammelfenster durch das Aktualitätsfenster (7 Tage) begrenzt.
        Assert.Equal(Utc(2026, 3, 18, 9, 0), request.CollectSince);

        Assert.Null(Calculator.Plan(new AppSettings(), request.ScheduledFor, lastRunEnd: Utc(2026, 3, 25, 9, 40)));
    }

    [Fact]
    public void Ohne_Hauptschalter_startet_nichts()
    {
        _time.SetUtcNow(Utc(2026, 3, 25, 9, 0));
        Assert.Null(Calculator.Plan(new AppSettings { Enabled = false }, lastScheduledFor: null, lastRunEnd: null));
    }

    [Fact]
    public void Sammelfenster_reicht_vom_letzten_Laufende_bis_jetzt()
    {
        var now = Utc(2026, 3, 24, 4, 0);
        Assert.Equal(Utc(2026, 3, 20, 4, 40), ScheduleCalculator.CollectSince(Utc(2026, 3, 20, 4, 40), now, 7));
        Assert.Equal(now.AddDays(-7), ScheduleCalculator.CollectSince(null, now, 7));
        Assert.Equal(now.AddDays(-2), ScheduleCalculator.CollectSince(Utc(2026, 3, 20, 4, 40), now, 2));
    }
}
