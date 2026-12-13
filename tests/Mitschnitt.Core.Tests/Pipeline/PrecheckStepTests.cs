using Microsoft.Extensions.Time.Testing;
using Mitschnitt.Core.Abstractions;
using Mitschnitt.Core.Claude;
using Mitschnitt.Core.Pipeline;
using Mitschnitt.Core.Pipeline.Steps;
using Mitschnitt.Core.Settings;
using Mitschnitt.Core.Storage.Repositories;
using Mitschnitt.Core.Tests.Storage;

namespace Mitschnitt.Core.Tests.Pipeline;

public sealed class PrecheckStepTests : TempDatabase
{
    private readonly FakeTimeProvider _time = new(T0);
    private readonly SettingsStore _settings = new(Path.Combine(Path.GetTempPath(), "mitschnitt-tests", Guid.NewGuid().ToString("N"), "settings.json"));
    private readonly FakeCheck _claude = new();
    private readonly FakeNetwork _network = new();
    private readonly ProgressReporter _progress = new();

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private RunRepository Runs => new(Database);

    private RunCheckpointStore Checkpoints => new(new RunStepRepository(Database), _time);

    private async Task<(RunStartResult Result, DummyStep Next)> RunAsync()
    {
        var next = new DummyStep(PipelineSteps.CollectDirect);
        var orchestrator = new RunOrchestrator(
            [new PrecheckStep(_settings, _claude, _network), next], Runs, Checkpoints, new RunLock(Runs), _progress, time: _time);
        var result = await orchestrator.StartAsync(new RunRequest { Trigger = RunTrigger.Manual, CollectSince = T0.AddDays(-3) }, Token)
            .WaitAsync(TimeSpan.FromSeconds(10), Token);
        return (result, next);
    }

    [Fact]
    public async Task Ohne_Ersteinrichtung_kein_Lauf_und_keine_Claude_Pruefung()
    {
        var (result, next) = await RunAsync();

        Assert.Equal(RunStatus.Blocked, result.FinalStatus);
        Assert.Equal(0, next.Executions);
        Assert.Equal(0, _claude.Calls);
        var checkpoint = Checkpoints.Get(result.RunId!.Value, PipelineSteps.Precheck)!;
        Assert.Equal(RunStepStatus.Failed, checkpoint.Status);
        Assert.Contains(PrecheckStep.OnboardingMissing, RunNotes.Read(Runs.Get(result.RunId.Value)!.Notes));
    }

    [Fact]
    public async Task Nach_Ersteinrichtung_mit_bereitem_Claude_geht_es_weiter()
    {
        _settings.Save(new AppSettings { OnboardingCompleted = true });

        var (result, next) = await RunAsync();

        Assert.Equal(RunStatus.Succeeded, result.FinalStatus);
        Assert.Equal(1, next.Executions);
        var run = Runs.Get(result.RunId!.Value)!;
        Assert.Equal("2.1.302", run.ClaudeCliVersion);
        Assert.Equal("standard", run.ClaudeProfile);
    }

    [Fact]
    public async Task Nicht_angemeldetes_Claude_blockiert_mit_Anleitung()
    {
        _settings.Save(new AppSettings { OnboardingCompleted = true });
        _claude.Result = _claude.Result with { Ok = false, Status = "Auth", Message = "Nicht angemeldet.", Hint = "Mit /login anmelden." };

        var (result, next) = await RunAsync();

        Assert.Equal(RunStatus.Blocked, result.FinalStatus);
        Assert.Equal(0, next.Executions);
        Assert.Contains("Nicht angemeldet. Mit /login anmelden.", RunNotes.Read(Runs.Get(result.RunId!.Value)!.Notes));
    }

    [Fact]
    public async Task Abo_Limit_haelt_den_Lauf_an_und_er_setzt_spaeter_fort()
    {
        _settings.Save(new AppSettings { OnboardingCompleted = true });
        var ready = _claude.Result;
        _claude.Result = ready with { Ok = false, Status = "UsageLimit", Message = "Limit." };
        var paused = 0;
        _progress.Changed += (_, p) =>
        {
            if (p.RunStatus == RunStatus.Paused)
            {
                paused++;
                _claude.Result = ready;
                _time.Advance(TimeSpan.FromHours(6));
            }
        };

        var (result, next) = await RunAsync();

        Assert.Equal(1, paused);
        Assert.Equal(2, _claude.Calls);
        Assert.Equal(RunStatus.Succeeded, result.FinalStatus);
        Assert.Equal(1, next.Executions);
    }

    [Fact]
    public async Task Ausgeschalteter_Hauptschalter_blockiert_ohne_Claude_Pruefung()
    {
        _settings.Save(new AppSettings { OnboardingCompleted = true, Enabled = false });

        var (result, next) = await RunAsync();

        Assert.Equal(RunStatus.Blocked, result.FinalStatus);
        Assert.Equal(0, next.Executions);
        Assert.Equal(0, _claude.Calls);
        Assert.Contains(PrecheckStep.SwitchedOff, RunNotes.Read(Runs.Get(result.RunId!.Value)!.Notes));
    }

    [Fact]
    public async Task Ohne_Netz_wird_der_Lauf_angehalten_und_spaeter_fortgesetzt()
    {
        _settings.Save(new AppSettings { OnboardingCompleted = true });
        _network.IsAvailable = false;
        var pauses = new List<string?>();
        _progress.Changed += (_, p) =>
        {
            if (p.RunStatus == RunStatus.Paused)
            {
                pauses.Add(p.Message);
                _network.IsAvailable = true;
                _time.Advance(TimeSpan.FromMinutes(10));
            }
        };

        var (result, next) = await RunAsync();

        Assert.Equal([PrecheckStep.NoNetwork], pauses);
        Assert.Equal(1, _claude.Calls);
        Assert.Equal(RunStatus.Succeeded, result.FinalStatus);
        Assert.Equal(1, next.Executions);
    }

    private sealed class FakeNetwork : INetworkStatus
    {
        public bool IsAvailable { get; set; } = true;
    }

    private sealed class FakeCheck : IClaudeCheck
    {
        public int Calls { get; private set; }

        public ClaudeCheck Result { get; set; } = new()
        {
            Ok = true, Status = "Ok", Profile = "standard", Version = "2.1.302", Message = "Bereit.",
        };

        public Task<ClaudeCheck> CheckAsync(string? profile, CancellationToken cancellationToken)
        {
            Calls++;
            return Task.FromResult(Result);
        }
    }
}
