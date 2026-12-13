using Microsoft.Extensions.Time.Testing;
using Mitschnitt.Core.Abstractions;
using Mitschnitt.Core.Pipeline;
using Mitschnitt.Core.Settings;
using Mitschnitt.Core.Storage.Repositories;
using Mitschnitt.Core.Tests.Fakes;
using Mitschnitt.Core.Tests.Storage;
using Mitschnitt.Core.Usage;

namespace Mitschnitt.Core.Tests.Pipeline;

/// <summary>Benachrichtigungen aus contracts/ui-contract.md für Abbruch, Blockade, Pause und Limit sowie „Lauf erneut anstoßen“.</summary>
public sealed class RunNotificationTests : TempDatabase
{
    private static readonly TimeSpan Wait = TimeSpan.FromSeconds(10);

    private readonly FakeTimeProvider _time = new(T0);
    private readonly ProgressReporter _progress = new();
    private readonly RecordingNotifier _notifier = new();

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private static RunRequest Request => new() { Trigger = RunTrigger.Manual, CollectSince = T0.AddDays(-3) };

    private RunRepository Runs => new(Database);

    private RunCheckpointStore Checkpoints => new(new RunStepRepository(Database), _time);

    [Fact]
    public void Texte_wie_im_UI_Vertrag()
    {
        Assert.Equal(
            new Notification("Lauf abgebrochen", "Lauf abgebrochen: Analyse – Zeitgrenze überschritten", "/overview/run/7", IsError: true),
            RunNotifications.Failed(7, PipelineSteps.Analyze, "Zeitgrenze überschritten "));
        Assert.Equal(
            new Notification("Lauf pausiert", "Claude-Limit erreicht – Lauf pausiert und setzt automatisch fort", "/overview/run/7"),
            RunNotifications.Paused(7, RunPauseReason.UsageLimit));
        Assert.Equal(RunNotifications.NoNetworkPaused, RunNotifications.Paused(7, RunPauseReason.NoNetwork).Message);
        Assert.Equal(
            new Notification("Anmeldung nötig", "Claude-Konto privat ist nicht angemeldet", "/settings/claude", IsError: true),
            RunNotifications.Blocked(7, "egal", loginRequired: true, "privat"));
        Assert.Equal("Claude-Konto standard ist nicht angemeldet", RunNotifications.Blocked(7, "egal", true, null).Message);
        Assert.Equal(
            new Notification("Lauf blockiert", "Lauf nicht möglich: Mitschnitt ist ausgeschaltet.", "/overview/run/7", IsError: true),
            RunNotifications.Blocked(7, "Mitschnitt ist ausgeschaltet.", loginRequired: false, "standard"));
        Assert.Equal(
            new Notification("Limit fast erreicht", "ElevenLabs: 82 % des Monatslimits verbraucht", "/usage"),
            RunNotifications.UsageWarning(new UsageStatus(UsageService.Elevenlabs, "2026-03", 82.7, 100, true)));
        Assert.Equal(
            "X (API): 80 % des Monatslimits verbraucht",
            RunNotifications.UsageWarning(new UsageStatus(UsageService.XApi, "2026-03", 8, 10, true)).Message);
    }

    [Fact]
    public async Task Fehlgeschlagener_Schritt_meldet_Schritt_und_Ursache()
    {
        var result = await Orchestrator(
            new DummyStep(PipelineSteps.Script, (_, _) => Task.FromResult(StepResult.Failed("Skript zweimal ungültig")))).StartAsync(Request, Token);

        Assert.Equal(RunStatus.Failed, result.FinalStatus);
        var shown = Assert.Single(_notifier.Shown);
        Assert.Equal($"Lauf abgebrochen: Skript – Skript zweimal ungültig", shown.Message);
        Assert.Equal(RunNotifications.RunRoute(result.RunId!.Value), shown.Route);
        Assert.True(shown.IsError);
        Assert.Equal("Skript zweimal ungültig", _progress.Current!.Message);
    }

    [Fact]
    public async Task Nicht_angemeldetes_Konto_fuehrt_zu_Einstellungen_Claude()
    {
        var result = await Orchestrator(new DummyStep(PipelineSteps.Precheck, (context, _) =>
        {
            context.SetClaudeInfo("2.1.0", "privat");
            throw new RunBlockedException("Claude-Konto privat ist abgemeldet. Bitte neu anmelden.", loginRequired: true);
        })).StartAsync(Request, Token);

        Assert.Equal(RunStatus.Blocked, result.FinalStatus);
        Assert.Equal(RunNotifications.Blocked(result.RunId!.Value, "", true, "privat"), Assert.Single(_notifier.Shown));
    }

    [Fact]
    public async Task Andere_Blockade_meldet_die_Ursache()
    {
        var result = await Orchestrator(new DummyStep(PipelineSteps.Precheck,
            (_, _) => throw new RunBlockedException("Claude CLI nicht gefunden."))).StartAsync(Request, Token);

        var shown = Assert.Single(_notifier.Shown);
        Assert.Equal("Lauf nicht möglich: Claude CLI nicht gefunden.", shown.Message);
        Assert.Equal(RunNotifications.RunRoute(result.RunId!.Value), shown.Route);
    }

    [Fact]
    public async Task Pause_wird_einmal_gemeldet_auch_bei_mehreren_Versuchen()
    {
        var attempts = 0;
        var precheck = new DummyStep(PipelineSteps.Precheck, (_, _) => ++attempts <= 3
            ? throw new RunPauseException(RunPauseReason.NoNetwork, "Kein Netz.")
            : Task.FromResult(StepResult.Done()));
        _progress.Changed += (_, p) =>
        {
            if (p.RunStatus == RunStatus.Paused)
            {
                _time.Advance(TimeSpan.FromMinutes(10));
            }
        };

        var result = await Orchestrator(precheck).StartAsync(Request, Token).WaitAsync(Wait, Token);

        Assert.Equal(RunStatus.Succeeded, result.FinalStatus);
        Assert.Equal(4, precheck.Executions);
        Assert.Equal([RunNotifications.Paused(result.RunId!.Value, RunPauseReason.NoNetwork)], _notifier.Shown);
    }

    [Fact]
    public async Task Neue_Pause_nach_Fortschritt_wird_wieder_gemeldet()
    {
        var limits = 0;
        IRunStep Limited(string name) => new DummyStep(name, (_, _) => ++limits is 1 or 3
            ? throw new RunPauseException(RunPauseReason.UsageLimit, "Limit.")
            : Task.FromResult(StepResult.Done()));
        _progress.Changed += (_, p) =>
        {
            if (p.RunStatus == RunStatus.Paused)
            {
                _time.Advance(TimeSpan.FromMinutes(30));
            }
        };

        var result = await Orchestrator(Limited(PipelineSteps.Analyze), Limited(PipelineSteps.Script)).StartAsync(Request, Token).WaitAsync(Wait, Token);

        Assert.Equal(RunStatus.Succeeded, result.FinalStatus);
        Assert.Equal(2, _notifier.Shown.Count);
        Assert.All(_notifier.Shown, n => Assert.Equal(RunNotifications.UsageLimitPaused, n.Message));
    }

    [Fact]
    public async Task Erneut_anstossen_beendet_die_Pause_sofort()
    {
        var orchestrator = Orchestrator(PausingOnce(RunPauseReason.UsageLimit, out var paused));
        Assert.False(orchestrator.RetryNow());

        var running = orchestrator.StartAsync(Request, Token);
        await paused.Task.WaitAsync(Wait, Token);
        await WaitUntilAsync(() => Runs.GetActive()?.Status == RunStatus.Paused);

        // Eine Pause wegen Abo-Limit endet nicht durch „Netz wieder da“, aber auf Wunsch.
        Assert.False(orchestrator.RetryNow(RunPauseReason.NoNetwork));
        await WaitUntilAsync(() => orchestrator.RetryNow());
        var result = await running.WaitAsync(Wait, Token);

        Assert.Equal(RunStatus.Succeeded, result.FinalStatus);
        Assert.Equal(T0, Runs.Get(result.RunId!.Value)!.FinishedAt);
        Assert.False(orchestrator.RetryNow());
    }

    [Fact]
    public async Task Netz_wieder_da_setzt_den_ohne_Netz_pausierten_Lauf_fort()
    {
        // quickstart.md › V14: Lauf ohne Netz PAUSED, setzt nach Wiederverbindung fort.
        var online = false;
        var precheck = new DummyStep(PipelineSteps.Precheck, (_, _) => online
            ? Task.FromResult(StepResult.Done())
            : throw new RunPauseException(RunPauseReason.NoNetwork, "Kein Netz – der Lauf wird automatisch fortgesetzt."));
        var collect = new DummyStep(PipelineSteps.CollectDirect);
        var orchestrator = Orchestrator(precheck, collect);

        var running = orchestrator.StartAsync(Request, Token);
        await WaitUntilAsync(() => Runs.GetActive()?.Status == RunStatus.Paused);
        Assert.Equal(0, collect.Executions);

        online = true;
        await WaitUntilAsync(() => orchestrator.RetryNow(RunPauseReason.NoNetwork));
        var result = await running.WaitAsync(Wait, Token);

        Assert.Equal(RunStatus.Succeeded, result.FinalStatus);
        Assert.Equal(1, collect.Executions);
        Assert.Equal([RunNotifications.Paused(result.RunId!.Value, RunPauseReason.NoNetwork)], _notifier.Shown);
    }

    [Fact]
    public async Task Lauf_erneut_anstossen_startet_nach_Abbruch_einen_neuen_Lauf()
    {
        var fail = true;
        var step = new DummyStep(PipelineSteps.Merge, (_, _) => Task.FromResult(fail ? StepResult.Failed("kaputt") : StepResult.Done()));
        using var launcher = Launcher(Orchestrator(step));

        Assert.True(launcher.TryStart(RunTrigger.Scheduled));
        await launcher.Completion.WaitAsync(Wait, Token);
        Assert.Equal(RunStatus.Failed, Runs.ListRecent(1).Single().Status);

        fail = false;
        Assert.Equal(RunRetryResult.Started, launcher.TryRetry());
        await launcher.Completion.WaitAsync(Wait, Token);

        var latest = Runs.ListRecent(1).Single();
        Assert.Equal(RunTrigger.Manual, latest.Trigger);
        Assert.Equal(RunStatus.Succeeded, latest.Status);
        Assert.Equal(2, Runs.ListRecent(10).Count);
    }

    [Fact]
    public async Task Lauf_erneut_anstossen_setzt_den_pausierten_Lauf_fort_statt_einen_zweiten_zu_starten()
    {
        var orchestrator = Orchestrator(PausingOnce(RunPauseReason.UsageLimit, out var paused));
        using var launcher = Launcher(orchestrator);

        Assert.True(launcher.TryStart(RunTrigger.Manual));
        await paused.Task.WaitAsync(Wait, Token);
        await WaitUntilAsync(() => launcher.TryRetry() == RunRetryResult.Resumed);
        await launcher.Completion.WaitAsync(Wait, Token);

        var run = Assert.Single(Runs.ListRecent(10));
        Assert.Equal(RunStatus.Succeeded, run.Status);
    }

    [Fact]
    public async Task Lauf_erneut_anstossen_waehrend_ein_Lauf_arbeitet_aendert_nichts()
    {
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var launcher = Launcher(Orchestrator(new DummyStep(PipelineSteps.Precheck, async (_, token) =>
        {
            started.TrySetResult();
            await release.Task.WaitAsync(token);
            return StepResult.Done();
        })));

        Assert.True(launcher.TryStart(RunTrigger.Manual));
        await started.Task.WaitAsync(Wait, Token);

        Assert.Equal(RunRetryResult.Busy, launcher.TryRetry());
        release.SetResult();
        await launcher.Completion.WaitAsync(Wait, Token);
        Assert.Single(Runs.ListRecent(10));
    }

    [Fact]
    public async Task Lauf_erneut_anstossen_setzt_einen_offenen_Lauf_ohne_Ausfuehrung_fort()
    {
        var runId = Runs.Add(new Run { Trigger = RunTrigger.Scheduled, CollectSince = T0, StartedAt = T0, Status = RunStatus.Paused });
        var finalize = new DummyStep(PipelineSteps.Finalize);
        using var launcher = Launcher(Orchestrator(finalize));

        Assert.Equal(RunRetryResult.Resumed, launcher.TryRetry());
        await launcher.Completion.WaitAsync(Wait, Token);

        Assert.Equal(RunStatus.Succeeded, Runs.Get(runId)!.Status);
        Assert.Equal(1, finalize.Executions);
    }

    private static DummyStep PausingOnce(RunPauseReason reason, out TaskCompletionSource paused)
    {
        var signal = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        paused = signal;
        var first = true;
        return new DummyStep(PipelineSteps.Analyze, (_, _) =>
        {
            if (first)
            {
                first = false;
                signal.TrySetResult();
                throw new RunPauseException(reason, "Pause.");
            }

            return Task.FromResult(StepResult.Done());
        });
    }

    private static async Task WaitUntilAsync(Func<bool> condition)
    {
        var deadline = DateTime.UtcNow + Wait;
        while (!condition())
        {
            Assert.True(DateTime.UtcNow < deadline, "Bedingung nicht rechtzeitig erfüllt.");
            await Task.Delay(10, Token);
        }
    }

    private RunOrchestrator Orchestrator(params IRunStep[] steps) =>
        new(steps, Runs, Checkpoints, new RunLock(Runs), _progress, time: _time, notifier: _notifier);

    private RunLauncher Launcher(RunOrchestrator orchestrator) =>
        new(orchestrator, Runs, new SettingsStore(Path.Combine(Path.GetDirectoryName(Database.Path)!, "settings.json")), _time);
}
