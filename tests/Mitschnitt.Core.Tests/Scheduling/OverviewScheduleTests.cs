using Microsoft.Extensions.Time.Testing;
using Mitschnitt.Core.Scheduling;
using Mitschnitt.Core.Settings;
using Mitschnitt.Core.Storage.Repositories;
using Mitschnitt.Core.Tests.Storage;

namespace Mitschnitt.Core.Tests.Scheduling;

/// <summary>Termin ist täglich 05:00 UTC; jetzt ist <c>T0</c> (08:30), der jüngste Termin also vor dreieinhalb Stunden.</summary>
public sealed class OverviewScheduleTests : TempDatabase
{
    private static readonly AppSettings _settings = new();

    private readonly FakeTimeProvider _time = new(T0);

    private static DateTimeOffset Due => T0.AddHours(-3.5);

    private RunRepository Runs => new(Database);

    private OverviewSchedule Schedule => new(new ScheduleCalculator(_time, TimeZoneInfo.Utc), Runs, new ChannelRepository(Database), _time);

    private void AddRun(RunKind kind, DateTimeOffset start, DateTimeOffset? end, RunStatus status = RunStatus.Succeeded, DateTimeOffset? scheduledFor = null)
    {
        var id = Runs.Add(new Run { Kind = kind, Trigger = RunTrigger.Scheduled, ScheduledFor = scheduledFor, CollectSince = start, StartedAt = start });
        Runs.SetStatus(id, status, end);
    }

    [Fact]
    public void Verpasster_Termin_wird_genau_einmal_nachgeholt()
    {
        AddRun(RunKind.Overview, Due.AddDays(-2), Due.AddDays(-2).AddMinutes(5));

        var request = Schedule.Plan(_settings)!;

        Assert.Equal((RunKind.Overview, RunTrigger.CatchUp, Due), (request.Kind, request.Trigger, request.ScheduledFor!.Value));
        Assert.Equal(Due.AddDays(-2).AddMinutes(5), request.CollectSince);

        // Auch ein gescheiterter Versuch zählt; der nächste Termin versucht es wieder.
        AddRun(RunKind.Overview, T0, T0.AddMinutes(1), RunStatus.Failed, Due);
        Assert.Null(Schedule.Plan(_settings));
        _time.Advance(TimeSpan.FromHours(21));
        Assert.Equal(RunTrigger.CatchUp, Schedule.Plan(_settings)!.Trigger);
    }

    [Fact]
    public void Puenktlich_ist_geplant_nicht_nachgeholt()
    {
        AddRun(RunKind.Overview, Due, Due.AddMinutes(5));
        _time.Advance(TimeSpan.FromHours(20.5) + TimeSpan.FromSeconds(30));

        Assert.Equal(RunTrigger.Scheduled, Schedule.Plan(_settings)!.Trigger);
    }

    [Fact]
    public void Ohne_bisherigen_Lauf_oder_ausgeschaltet_startet_nichts()
    {
        Assert.Null(Schedule.Plan(_settings));

        AddRun(RunKind.Overview, Due.AddDays(-2), Due.AddDays(-2));
        Assert.Null(Schedule.Plan(_settings with { Enabled = false }));
        Assert.Null(Schedule.Plan(_settings with { Overview = new OverviewSettings { Enabled = false } }));
        Assert.Null(Schedule.Next(_settings with { Overview = new OverviewSettings { Enabled = false } }));
        Assert.Equal(Due.AddDays(1), Schedule.Next(_settings));
    }

    [Theory]
    [InlineData(-30, 30, null, RunStatus.Succeeded, true)] // lief zum Termin
    [InlineData(60, 90, null, RunStatus.Nothing, true)] // danach
    [InlineData(-60, -5, 0, RunStatus.Succeeded, true)] // gleicher Termin, früher fertig
    [InlineData(-60, -5, null, RunStatus.Succeeded, false)] // davor fertig
    [InlineData(-30, 30, null, RunStatus.Failed, false)] // gescheitert
    public void Podcast_Lauf_ersetzt_den_Ueberblick(int start, int end, int? scheduled, RunStatus status, bool covered)
    {
        AddRun(RunKind.Podcast, Due.AddMinutes(start), Due.AddMinutes(end), status, scheduled is { } s ? Due.AddMinutes(s) : null);

        Assert.Equal(covered, Schedule.Plan(_settings) is null);
    }

    [Fact]
    public void Ueberblick_zaehlt_nicht_als_Termin_der_Folge()
    {
        AddRun(RunKind.Overview, T0, T0.AddMinutes(1), scheduledFor: Due);

        Assert.Null(Runs.GetLatestScheduledFor());
        Assert.Null(Runs.GetLatest(RunKind.Podcast));
        Assert.Null(Runs.GetLatestCompleted(RunKind.Podcast));
        Assert.NotNull(Runs.GetLatestCompleted());
    }
}
