using NewsPlug.Core.Episodes;
using NewsPlug.Core.Hosting;
using NewsPlug.Core.Pipeline;
using NewsPlug.Core.Settings;
using NewsPlug.Core.Storage.Repositories;
using NewsPlug.Core.Tests.Storage;

namespace NewsPlug.Core.Tests.Pipeline;

public sealed class AppStatusServiceTests : TempDatabase
{
    private readonly SettingsStore _settings;
    private readonly ProgressReporter _progress = new();

    public AppStatusServiceTests()
    {
        _settings = new SettingsStore(Path.Combine(Path.GetDirectoryName(Database.Path)!, "settings.json"));
    }

    private RunRepository Runs => new(Database);

    [Fact]
    public void Ohne_Laeufe_nur_Einstellungen_und_Termin()
    {
        var status = Service(_ => T0.AddDays(1)).Get();

        Assert.True(status.Enabled);
        Assert.False(status.OnboardingCompleted);
        Assert.Equal(T0.AddDays(1), status.NextRunAt);
        Assert.Null(status.ActiveRun);
        Assert.Null(status.LastRun);
        Assert.Null(status.LatestEpisode);
    }

    [Fact]
    public void Hauptschalter_aus_hat_keinen_Termin()
    {
        _settings.Save(new AppSettings { Enabled = false });

        var status = Service(_ => T0.AddDays(1)).Get();

        Assert.False(status.Enabled);
        Assert.Null(status.NextRunAt);
    }

    [Fact]
    public void Aktiver_Lauf_mit_gemeldetem_Schritt()
    {
        var runId = Runs.Add(new Run { Trigger = RunTrigger.Manual, CollectSince = T0, StartedAt = T0 });
        Assert.Equal("RUNNING", Service().Get().ActiveRun!.Status);

        _progress.Report(new RunProgress
        {
            RunId = runId, RunStatus = RunStatus.Running, Step = PipelineSteps.Analyze, Item = "3/6", StepStatus = RunStepStatus.Running,
        });
        var active = Service().Get().ActiveRun!;

        Assert.Equal(runId, active.RunId);
        Assert.Equal("ANALYZE", active.Step);
        Assert.Equal("3/6", active.Item);
        Assert.Equal("RUNNING", active.StepStatus);
        Assert.Equal(runId, Service().Get().LastRun!.Id);
    }

    [Fact]
    public void Letzter_Lauf_mit_Hinweis_und_Folge()
    {
        var runId = Runs.Add(new Run { Trigger = RunTrigger.Manual, CollectSince = T0, StartedAt = T0 });
        Runs.SetNotes(runId, "[\"erst\",\"Claude nicht angemeldet\"]");
        Runs.SetStatus(runId, RunStatus.Blocked, T0.AddMinutes(1));
        _progress.Report(new RunProgress { RunId = runId, RunStatus = RunStatus.Blocked });

        var status = Service().Get();

        Assert.Null(status.ActiveRun);
        Assert.Equal("BLOCKED", status.LastRun!.Status);
        Assert.Equal("Claude nicht angemeldet", status.LastRun.Message);
        Assert.Null(status.LastRun.EpisodeId);

        var nextId = Runs.Add(new Run { Trigger = RunTrigger.Manual, CollectSince = T0, StartedAt = T0.AddHours(1) });
        Runs.SetStatus(nextId, RunStatus.Succeeded, T0.AddHours(2));
        var episodeId = new EpisodeRepository(Database).Add(new Episode
        {
            RunId = nextId, Kind = EpisodeKind.Full, Title = "Neu", Hook = "h", Script = "{}", CreatedAt = T0.AddHours(2),
        });

        status = Service().Get();
        Assert.Equal(nextId, status.LastRun!.Id);
        Assert.Equal(episodeId, status.LastRun.EpisodeId);
        Assert.Equal("Neu", status.LatestEpisode!.Title);
    }

    private AppStatusService Service(Func<AppSettings, DateTimeOffset?>? nextRun = null)
    {
        var paths = new AppPaths(Path.Combine(Path.GetDirectoryName(Database.Path)!, "app"));
        var archive = new EpisodeArchive(
            new EpisodeRepository(Database), new EpisodeTopicRepository(Database), new RatingRepository(Database), Runs, paths);
        return new AppStatusService(_settings, Runs, new EpisodeRepository(Database), archive, _progress, nextRun);
    }
}
