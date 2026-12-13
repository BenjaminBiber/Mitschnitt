using Microsoft.Extensions.Time.Testing;
using Mitschnitt.Core.Pipeline;
using Mitschnitt.Core.Settings;
using Mitschnitt.Core.Storage.Repositories;
using Mitschnitt.Core.Tests.Storage;

namespace Mitschnitt.Core.Tests.Pipeline;

public sealed class RunLauncherTests : TempDatabase
{
    private static readonly TimeSpan Wait = TimeSpan.FromSeconds(10);

    private readonly FakeTimeProvider _time = new(T0);
    private readonly SettingsStore _settings;

    public RunLauncherTests()
    {
        _settings = new SettingsStore(Path.Combine(Path.GetDirectoryName(Database.Path)!, "settings.json"));
    }

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private RunRepository Runs => new(Database);

    [Fact]
    public async Task Zweiter_Start_waehrend_eines_Laufs_wird_abgelehnt()
    {
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var step = new DummyStep(PipelineSteps.Precheck, async (_, token) =>
        {
            started.TrySetResult();
            await release.Task.WaitAsync(token);
            return StepResult.Done();
        });
        using var launcher = Launcher(step);

        Assert.True(launcher.TryStart(RunTrigger.Manual));
        await started.Task.WaitAsync(Wait, Token);

        Assert.True(launcher.IsActive);
        Assert.False(launcher.TryStart(RunTrigger.Manual));
        release.SetResult();
        await launcher.Completion.WaitAsync(Wait, Token);

        Assert.False(launcher.IsActive);
        var run = Assert.Single(Runs.ListRecent(10));
        Assert.Equal(RunTrigger.Manual, run.Trigger);
        Assert.Equal(RunStatus.Succeeded, run.Status);
        Assert.Equal(1, step.Executions);

        Assert.True(launcher.TryStart(RunTrigger.Manual));
        await launcher.Completion.WaitAsync(Wait, Token);
        Assert.Equal(2, Runs.ListRecent(10).Count);
    }

    [Fact]
    public void Aktiver_Lauf_in_der_Datenbank_blockiert_den_Start()
    {
        var runId = Runs.Add(new Run { Trigger = RunTrigger.Scheduled, CollectSince = T0, StartedAt = T0 });
        Runs.SetStatus(runId, RunStatus.Paused);
        using var launcher = Launcher(new DummyStep(PipelineSteps.Precheck));

        Assert.True(launcher.IsActive);
        Assert.False(launcher.TryStart(RunTrigger.Manual));
        Assert.Single(Runs.ListRecent(10));
    }

    [Fact]
    public void Sammelfenster_ab_Ende_des_letzten_abgeschlossenen_Laufs_hoechstens_Aktualitaetsfenster()
    {
        using var launcher = Launcher(new DummyStep(PipelineSteps.Precheck));
        Assert.Equal(T0.AddDays(-7), launcher.CollectSince());

        AddFinished(T0.AddDays(-20), RunStatus.Succeeded);
        Assert.Equal(T0.AddDays(-7), launcher.CollectSince());

        AddFinished(T0.AddDays(-2), RunStatus.Nothing);
        AddFinished(T0.AddDays(-1), RunStatus.Failed);
        Assert.Equal(T0.AddDays(-2), launcher.CollectSince());

        _settings.Save(new AppSettings { FreshnessDays = 1 });
        Assert.Equal(T0.AddDays(-1), launcher.CollectSince());
    }

    [Fact]
    public async Task Beenden_bricht_den_Lauf_ab_und_laesst_ihn_zum_Fortsetzen_aktiv()
    {
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var launcher = Launcher(new DummyStep(PipelineSteps.Precheck, async (_, token) =>
        {
            started.TrySetResult();
            await Task.Delay(Timeout.Infinite, token);
            return StepResult.Done();
        }));
        Assert.True(launcher.TryStart(RunTrigger.Manual));
        await started.Task.WaitAsync(Wait, Token);

        launcher.Dispose();
        await launcher.Completion.WaitAsync(Wait, Token);

        Assert.Equal(RunStatus.Running, Runs.GetActive()!.Status);
        Assert.False(launcher.TryStart(RunTrigger.Manual));
    }

    private void AddFinished(DateTimeOffset finishedAt, RunStatus status)
    {
        var id = Runs.Add(new Run { Trigger = RunTrigger.Scheduled, CollectSince = finishedAt, StartedAt = finishedAt.AddMinutes(-10) });
        Runs.SetStatus(id, status, finishedAt);
    }

    private RunLauncher Launcher(params IRunStep[] steps)
    {
        var checkpoints = new RunCheckpointStore(new RunStepRepository(Database), _time);
        var orchestrator = new RunOrchestrator(steps, Runs, checkpoints, new RunLock(Runs), new ProgressReporter(), time: _time);
        return new RunLauncher(orchestrator, Runs, _settings, _time);
    }
}
