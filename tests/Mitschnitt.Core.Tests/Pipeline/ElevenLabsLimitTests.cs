using System.Text.Json;
using Microsoft.Extensions.Time.Testing;
using Mitschnitt.Core.Pipeline;
using Mitschnitt.Core.Pipeline.Steps;
using Mitschnitt.Core.Settings;
using Mitschnitt.Core.Storage.Repositories;
using Mitschnitt.Core.Tests.Fakes;
using Mitschnitt.Core.Tests.Storage;
using Mitschnitt.Core.Usage;

namespace Mitschnitt.Core.Tests.Pipeline;

/// <summary>
/// quickstart.md › V12: ElevenLabs-Limit auf 100 Credits – Warnung ab 80 %, Ersatzstimme, Limit nicht überschritten. Mit
/// gemeinsamem Verbrauchsbuch, dessen Limits aus den gespeicherten Einstellungen gelesen werden.
/// </summary>
public sealed class ElevenLabsLimitTests : TempDatabase, IDisposable
{
    private readonly FakeTimeProvider _time = new(T0);
    private readonly string _root = Path.Combine(Path.GetTempPath(), "mitschnitt-tests", Guid.NewGuid().ToString("N"));
    private readonly SettingsStore _settings;
    private readonly FakeSpeechVoices _voices = new();
    private readonly RecordingNotifier _notifier = new();
    private readonly UsageLedger _ledger;

    public ElevenLabsLimitTests()
    {
        _settings = new SettingsStore(Path.Combine(_root, "settings.json"));
        _ledger = new UsageLedger(new UsageLedgerRepository(Database), new ClaudeCallRepository(Database),
            new LimitPolicy(() => _settings.Load().Limits), _time);
    }

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private RunRepository Runs => new(Database);

    private EpisodeRepository Episodes => new(Database);

    void IDisposable.Dispose()
    {
        if (Directory.Exists(_root))
        {
            Directory.Delete(_root, recursive: true);
        }

        Dispose();
    }

    [Fact]
    public async Task Warnung_ab_80_Prozent_Ersatzstimme_und_Limit_wird_nicht_ueberschritten()
    {
        using var warnings = new UsageWarningNotifier(_ledger, _notifier);
        warnings.Start();
        warnings.Start();

        // Das Limit wird nach dem Start geändert und gilt ohne Neustart.
        Assert.Equal(56000, _ledger.Remaining(UsageService.Elevenlabs));
        _settings.Save(new AppSettings { Limits = new LimitSettings { ElevenLabsCreditsPerMonth = 100 } });

        _ledger.Book(_ledger.Reserve(UsageService.Elevenlabs, 50)!, 50, "Probe");
        Assert.Empty(_notifier.Shown);
        _ledger.Book(_ledger.Reserve(UsageService.Elevenlabs, 40)!, 32, "Probe");
        _ledger.Book(_ledger.Reserve(UsageService.Elevenlabs, 5)!, 5, "Probe");

        var warning = Assert.Single(_notifier.Shown);
        Assert.Equal("ElevenLabs: 82 % des Monatslimits verbraucht", warning.Message);
        Assert.Equal(RunNotifications.UsageRoute, warning.Route);

        var result = await RunSpeechAsync();

        Assert.Equal(RunStatus.Partial, result.FinalStatus);
        Assert.Empty(_voices.ElevenLabs.Chunks);
        Assert.NotEmpty(_voices.Windows.Chunks);
        Assert.Contains(SpeechStep.QuotaNote, RunNotes.Read(Runs.Get(result.RunId!.Value)!.Notes));
        Assert.Equal(AudioVoice.Windows, Episodes.GetByRun(result.RunId.Value)!.AudioVoice);
        Assert.Equal(87, _ledger.Used(UsageService.Elevenlabs));
        Assert.Null(_ledger.Reserve(UsageService.Elevenlabs, 14));
        Assert.Single(_notifier.Shown);
    }

    private async Task<RunStartResult> RunSpeechAsync()
    {
        var script = JsonSerializer.Serialize(new { dialogue = new[] { new { speaker = "A", text = "Heute geht es um Claude Code und Skills." } } });
        var checkpoints = new RunCheckpointStore(new RunStepRepository(Database), _time);
        var orchestrator = new RunOrchestrator(
            [
                new DummyStep(PipelineSteps.Select, (context, _) =>
                {
                    Episodes.Add(new Episode { RunId = context.RunId, Kind = EpisodeKind.Short, Title = "Skills", Hook = "", Script = script, CreatedAt = T0 });
                    return Task.FromResult(StepResult.Done());
                }),
                new SpeechStep(_settings, Episodes, new PronunciationRepository(Database), _voices, new UsageLedgerRepository(Database),
                    Path.Combine(_root, "media"), Path.Combine(_root, "work"), _time),
            ],
            Runs, checkpoints, new RunLock(Runs), new ProgressReporter(), time: _time, notifier: _notifier);
        return await orchestrator.StartAsync(new RunRequest { Trigger = RunTrigger.Manual, CollectSince = T0.AddDays(-7) }, Token)
            .WaitAsync(TimeSpan.FromSeconds(10), Token);
    }
}
