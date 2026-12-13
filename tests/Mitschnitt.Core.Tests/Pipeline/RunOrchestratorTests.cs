using Microsoft.Extensions.Time.Testing;
using Mitschnitt.Core.Claude;
using Mitschnitt.Core.Pipeline;
using Mitschnitt.Core.Storage.Repositories;
using Mitschnitt.Core.Tests.Storage;

namespace Mitschnitt.Core.Tests.Pipeline;

public sealed class RunOrchestratorTests : TempDatabase
{
    private static readonly TimeSpan Wait = TimeSpan.FromSeconds(10);

    private readonly FakeTimeProvider _time = new(T0);
    private readonly ProgressReporter _progress = new();

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private static RunRequest Request => new() { Trigger = RunTrigger.Manual, CollectSince = T0.AddDays(-3) };

    private RunRepository Runs => new(Database);

    private RunCheckpointStore Checkpoints => new(new RunStepRepository(Database), _time);

    [Fact]
    public async Task Schritte_laufen_in_Vertragsreihenfolge_und_enden_erfolgreich()
    {
        var order = new List<string>();
        DummyStep Step(string name) => new(name, (_, _) =>
        {
            order.Add(name);
            return Task.FromResult(StepResult.Done($"{{\"step\":\"{name}\"}}"));
        });

        var result = await Orchestrator(Step(PipelineSteps.Finalize), Step(PipelineSteps.Precheck), Step(PipelineSteps.Select))
            .StartAsync(Request, Token);

        Assert.Equal(RunStartStatus.Completed, result.Status);
        Assert.Equal(RunStatus.Succeeded, result.FinalStatus);
        Assert.Equal([PipelineSteps.Precheck, PipelineSteps.Select, PipelineSteps.Finalize], order);
        var run = Runs.Get(result.RunId!.Value)!;
        Assert.Equal(RunStatus.Succeeded, run.Status);
        Assert.Equal(T0, run.FinishedAt);
        Assert.All(Checkpoints.List(run.Id), c => Assert.Equal(RunStepStatus.Done, c.Status));
        Assert.Equal("{\"step\":\"SELECT\"}", Checkpoints.Get(run.Id, PipelineSteps.Select)!.Output);
        Assert.True(_progress.Current!.IsFinished);
    }

    [Fact]
    public async Task Fortsetzung_ueberspringt_erledigte_und_uebersprungene_Schritte_und_fertige_Elemente()
    {
        var secondItemStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var firstRun = new[]
        {
            new DummyStep(PipelineSteps.Precheck, (_, _) => Task.FromResult(StepResult.Done("{\"ok\":true}"))),
            new DummyStep(PipelineSteps.CollectWeb, (_, _) => Task.FromResult(StepResult.Skipped("keine Web-Quellen"))),
            new DummyStep(PipelineSteps.Analyze, async (context, token) =>
            {
                await context.RunItemAsync("topic:1", _ => Task.FromResult(StepResult.Done("1")), token);
                await context.RunItemAsync("topic:2", async itemToken =>
                {
                    secondItemStarted.SetResult();
                    await Task.Delay(Timeout.Infinite, itemToken);
                    return StepResult.Done("2");
                }, token);
                return StepResult.Done();
            }),
        };
        using var shutdown = CancellationTokenSource.CreateLinkedTokenSource(Token);
        var running = Orchestrator(firstRun).StartAsync(Request, shutdown.Token);
        await secondItemStarted.Task.WaitAsync(Wait, Token);
        await shutdown.CancelAsync();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => running);

        var active = Runs.GetActive()!;
        Assert.Equal(RunStatus.Running, active.Status);

        var items = new List<string>();
        string? precheckOutput = null;
        var precheck = new DummyStep(PipelineSteps.Precheck);
        var collectWeb = new DummyStep(PipelineSteps.CollectWeb);
        var analyze = new DummyStep(PipelineSteps.Analyze, async (context, token) =>
        {
            precheckOutput = context.GetOutput(PipelineSteps.Precheck);
            var first = await context.RunItemAsync("topic:1", _ =>
            {
                items.Add("topic:1");
                return Task.FromResult(StepResult.Done("neu"));
            }, token);
            await context.RunItemAsync("topic:2", _ =>
            {
                items.Add("topic:2");
                return Task.FromResult(StepResult.Done("2"));
            }, token);
            Assert.Equal("1", first.Output);
            return StepResult.Done();
        });

        var result = await Orchestrator(precheck, collectWeb, analyze).ResumeAsync(Token);

        Assert.Equal(RunStartResult.Completed(active.Id, RunStatus.Succeeded), result);
        Assert.Equal(0, precheck.Executions);
        Assert.Equal(0, collectWeb.Executions);
        Assert.Equal(1, analyze.Executions);
        Assert.Equal(["topic:2"], items);
        Assert.Equal("{\"ok\":true}", precheckOutput);
        Assert.Equal(2, Checkpoints.Get(active.Id, PipelineSteps.Analyze)!.Attempts);
        Assert.Equal(1, Checkpoints.Get(active.Id, PipelineSteps.Analyze, "topic:1")!.Attempts);
        Assert.Equal(RunStepStatus.Skipped, Checkpoints.Get(active.Id, PipelineSteps.CollectWeb)!.Status);
        Assert.Equal("keine Web-Quellen", Checkpoints.Get(active.Id, PipelineSteps.CollectWeb)!.Error);
    }

    [Fact]
    public async Task Nur_ein_Lauf_gleichzeitig()
    {
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var orchestrator = Orchestrator(new DummyStep(PipelineSteps.Precheck, async (_, token) =>
        {
            started.TrySetResult();
            await release.Task.WaitAsync(token);
            return StepResult.Done();
        }));

        var first = orchestrator.StartAsync(Request, Token);
        await started.Task.WaitAsync(Wait, Token);
        var runId = Runs.GetActive()!.Id;

        Assert.True(orchestrator.IsBusy);
        Assert.Equal(RunStartResult.Busy(runId), await orchestrator.StartAsync(Request, Token));
        Assert.Equal(RunStartResult.Busy(runId), await orchestrator.ResumeAsync(Token));

        // Zweite Instanz ohne gemeinsame Sperre im Prozess: die Datenbank verhindert den zweiten Lauf.
        var other = Orchestrator(new DummyStep(PipelineSteps.Precheck));
        Assert.Equal(RunStartResult.Busy(runId), await other.StartAsync(Request, Token));
        Assert.Single(Runs.ListRecent(10));

        release.SetResult();
        Assert.Equal(RunStartResult.Completed(runId, RunStatus.Succeeded), await first);
        Assert.False(orchestrator.IsBusy);

        var next = await orchestrator.StartAsync(Request, Token);
        Assert.Equal(RunStartStatus.Completed, next.Status);
        Assert.NotEqual(runId, next.RunId);
    }

    [Fact]
    public async Task Abo_Limit_pausiert_und_setzt_nach_30_Minuten_am_Checkpoint_fort()
    {
        var calls = new List<string>();
        var limitHit = false;
        var analyze = new DummyStep(PipelineSteps.Analyze, async (context, token) =>
        {
            foreach (var key in new[] { "topic:1", "topic:2" })
            {
                await context.RunItemAsync(key, _ =>
                {
                    calls.Add(key);
                    if (key == "topic:2" && !limitHit)
                    {
                        limitHit = true;
                        RunPauseException.ThrowIfUsageLimit(new ClaudeOutcome { Kind = ClaudeOutcomeKind.UsageLimit });
                    }

                    return Task.FromResult(StepResult.Done());
                }, token);
            }

            return StepResult.Done();
        });
        var paused = new TaskCompletionSource<RunProgress>(TaskCreationOptions.RunContinuationsAsynchronously);
        _progress.Changed += (_, p) =>
        {
            if (p.RunStatus == RunStatus.Paused)
            {
                paused.TrySetResult(p);
            }
        };

        var running = Orchestrator(new DummyStep(PipelineSteps.Precheck), analyze).StartAsync(Request, Token);
        var pause = await paused.Task.WaitAsync(Wait, Token);

        Assert.Contains("Nutzungslimit", pause.Message, StringComparison.Ordinal);
        var run = Runs.GetActive()!;
        Assert.Equal(RunStatus.Paused, run.Status);
        Assert.Equal(RunStepStatus.Paused, Checkpoints.Get(run.Id, PipelineSteps.Analyze)!.Status);
        Assert.Equal(RunStepStatus.Paused, Checkpoints.Get(run.Id, PipelineSteps.Analyze, "topic:2")!.Status);
        Assert.Equal(RunStepStatus.Done, Checkpoints.Get(run.Id, PipelineSteps.Analyze, "topic:1")!.Status);

        _time.Advance(TimeSpan.FromMinutes(29));
        await Task.Delay(50, Token);
        Assert.False(running.IsCompleted);

        _time.Advance(TimeSpan.FromMinutes(1));
        var result = await running.WaitAsync(Wait, Token);

        Assert.Equal(RunStatus.Succeeded, result.FinalStatus);
        Assert.Equal(["topic:1", "topic:2", "topic:2"], calls);
        Assert.Equal(2, Checkpoints.Get(run.Id, PipelineSteps.Analyze)!.Attempts);
        Assert.Equal(T0.AddMinutes(30), Runs.Get(run.Id)!.FinishedAt);
    }

    [Fact]
    public async Task Ohne_Netz_alle_10_Minuten_neu_und_nach_3_Stunden_fehlgeschlagen()
    {
        var precheck = new DummyStep(PipelineSteps.Precheck,
            (_, _) => throw new RunPauseException(RunPauseReason.NoNetwork, "Kein Netz."));
        var collect = new DummyStep(PipelineSteps.CollectDirect);
        _progress.Changed += (_, p) =>
        {
            if (p.RunStatus == RunStatus.Paused)
            {
                _time.Advance(TimeSpan.FromMinutes(10));
            }
        };

        var result = await Orchestrator(precheck, collect).StartAsync(Request, Token).WaitAsync(Wait, Token);

        Assert.Equal(RunStatus.Failed, result.FinalStatus);
        Assert.Equal(19, precheck.Executions);
        Assert.Equal(0, collect.Executions);
        var run = Runs.Get(result.RunId!.Value)!;
        Assert.Equal(T0.AddHours(3), run.FinishedAt);
        Assert.Contains("kein Netz", run.Notes, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Angehaltener_Lauf_wird_nach_App_Neustart_fortgesetzt()
    {
        var runId = Runs.Add(new Run { Trigger = RunTrigger.Scheduled, CollectSince = T0, StartedAt = T0, Status = RunStatus.Paused });
        Checkpoints.Finish(Checkpoints.Start(runId, PipelineSteps.Precheck), StepResult.Done());
        var precheck = new DummyStep(PipelineSteps.Precheck);
        var finalize = new DummyStep(PipelineSteps.Finalize);

        var result = await Orchestrator(precheck, finalize).ResumeAsync(Token);

        Assert.Equal(RunStartResult.Completed(runId, RunStatus.Succeeded), result);
        Assert.Equal(0, precheck.Executions);
        Assert.Equal(1, finalize.Executions);
        Assert.Equal(RunStartResult.NothingToResume, await Orchestrator(precheck).ResumeAsync(Token));
    }

    [Fact]
    public async Task Flaute_ueberspringt_bis_Finalize_und_endet_mit_Nothing()
    {
        var analyze = new DummyStep(PipelineSteps.Analyze);
        var speech = new DummyStep(PipelineSteps.Speech);
        var finalize = new DummyStep(PipelineSteps.Finalize);

        var result = await Orchestrator(
            new DummyStep(PipelineSteps.Select, (_, _) => Task.FromResult(StepResult.Nothing("{\"topics\":[]}"))),
            analyze, speech, finalize).StartAsync(Request, Token);

        Assert.Equal(RunStatus.Nothing, result.FinalStatus);
        Assert.Equal(0, analyze.Executions);
        Assert.Equal(0, speech.Executions);
        Assert.Equal(1, finalize.Executions);
        var skipped = Checkpoints.Get(result.RunId!.Value, PipelineSteps.Analyze)!;
        Assert.Equal(RunStepStatus.Skipped, skipped.Status);
        Assert.Equal(RunOrchestrator.NothingReason, skipped.Error);
        Assert.Equal(RunStepStatus.Done, Checkpoints.Get(result.RunId.Value, PipelineSteps.Select)!.Status);
    }

    [Fact]
    public async Task Hinweise_landen_in_runs_notes_und_machen_den_Lauf_partial()
    {
        var collect = new DummyStep(PipelineSteps.CollectDirect, async (context, token) =>
        {
            var failed = await context.RunItemAsync("source:12", _ => throw new HttpRequestException("503"), token);
            Assert.Equal(StepResultKind.Failed, failed.Kind);
            context.AddNote("Quelle Reddit ausgefallen");
            context.AddNote("Quelle Reddit ausgefallen");
            context.ReportItem(1, 1);
            return StepResult.Done();
        });

        var result = await Orchestrator(collect).StartAsync(Request, Token);

        Assert.Equal(RunStatus.Partial, result.FinalStatus);
        Assert.Equal("[\"Quelle Reddit ausgefallen\"]", Runs.Get(result.RunId!.Value)!.Notes);
        var item = Checkpoints.Get(result.RunId.Value, PipelineSteps.CollectDirect, "source:12")!;
        Assert.Equal(RunStepStatus.Failed, item.Status);
        Assert.Equal("503", item.Error);
    }

    [Fact]
    public async Task Fortschritt_meldet_Schritt_und_Element()
    {
        var reports = new List<RunProgress>();
        _progress.Changed += (_, p) => reports.Add(p);

        var result = await Orchestrator(new DummyStep(PipelineSteps.Analyze, (context, _) =>
        {
            context.ReportItem(3, 6);
            return Task.FromResult(StepResult.Done());
        })).StartAsync(Request, Token);

        var runId = result.RunId!.Value;
        Assert.Equal(
        [
            new RunProgress { RunId = runId, RunStatus = RunStatus.Running, Step = PipelineSteps.Analyze, StepStatus = RunStepStatus.Running },
            new RunProgress { RunId = runId, RunStatus = RunStatus.Running, Step = PipelineSteps.Analyze, Item = "3/6", StepStatus = RunStepStatus.Running },
            new RunProgress { RunId = runId, RunStatus = RunStatus.Running, Step = PipelineSteps.Analyze, StepStatus = RunStepStatus.Done },
            new RunProgress { RunId = runId, RunStatus = RunStatus.Succeeded },
        ], reports);
    }

    [Fact]
    public async Task Fehlgeschlagener_Schritt_beendet_den_Lauf_mit_Failed()
    {
        var select = new DummyStep(PipelineSteps.Select);
        var result = await Orchestrator(
            new DummyStep(PipelineSteps.Merge, (_, _) => throw new InvalidOperationException("kaputt")),
            select).StartAsync(Request, Token);

        Assert.Equal(RunStatus.Failed, result.FinalStatus);
        Assert.Equal(0, select.Executions);
        var checkpoint = Checkpoints.Get(result.RunId!.Value, PipelineSteps.Merge)!;
        Assert.Equal(RunStepStatus.Failed, checkpoint.Status);
        Assert.Equal("kaputt", checkpoint.Error);
        Assert.Contains("MERGE: kaputt", Runs.Get(result.RunId.Value)!.Notes, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Claude_nicht_nutzbar_blockiert_den_Lauf()
    {
        var collect = new DummyStep(PipelineSteps.CollectDirect);
        var result = await Orchestrator(
            new DummyStep(PipelineSteps.Precheck, (_, _) => throw new RunBlockedException("Claude-Konto standard neu anmelden")),
            collect).StartAsync(Request, Token);

        Assert.Equal(RunStatus.Blocked, result.FinalStatus);
        Assert.Equal(0, collect.Executions);
        Assert.Null(Runs.GetActive());
        Assert.Equal(RunStepStatus.Failed, Checkpoints.Get(result.RunId!.Value, PipelineSteps.Precheck)!.Status);
    }

    [Fact]
    public void Unbekannte_oder_doppelte_Schritte_werden_abgelehnt()
    {
        Assert.Throws<ArgumentException>(() => Orchestrator(new DummyStep("FOO")));
        Assert.Throws<ArgumentException>(() => Orchestrator(new DummyStep(PipelineSteps.Merge), new DummyStep(PipelineSteps.Merge)));
    }

    [Fact]
    public async Task Lauf_haelt_das_Claude_Tor_waehrend_der_Schritte_und_gibt_es_danach_frei()
    {
        using var gate = new ClaudeCallGate();
        bool? busyDuringStep = null;
        var step = new DummyStep(PipelineSteps.Precheck, (_, _) =>
        {
            busyDuringStep = gate.IsBusy;
            return Task.FromResult(StepResult.Done("{}"));
        });

        var result = await new RunOrchestrator([step], Runs, Checkpoints, new RunLock(Runs), _progress, time: _time, claudeGate: gate)
            .StartAsync(Request, Token);

        Assert.Equal(RunStatus.Succeeded, result.FinalStatus);
        Assert.True(busyDuringStep);
        Assert.False(gate.IsBusy);
    }

    [Fact]
    public async Task Lauf_wartet_auf_eine_laufende_Steckbrief_Aktualisierung()
    {
        using var gate = new ClaudeCallGate();
        var brief = await gate.EnterAsync(Token);
        var stepStarted = false;
        var step = new DummyStep(PipelineSteps.Precheck, (_, _) =>
        {
            stepStarted = true;
            return Task.FromResult(StepResult.Done("{}"));
        });

        var run = new RunOrchestrator([step], Runs, Checkpoints, new RunLock(Runs), _progress, time: _time, claudeGate: gate)
            .StartAsync(Request, Token);
        await Task.Delay(100, Token);
        Assert.False(stepStarted);

        brief.Dispose();
        var result = await run.WaitAsync(Wait, Token);

        Assert.True(stepStarted);
        Assert.Equal(RunStatus.Succeeded, result.FinalStatus);
    }

    private RunOrchestrator Orchestrator(params IRunStep[] steps) =>
        new(steps, Runs, Checkpoints, new RunLock(Runs), _progress, time: _time);
}
