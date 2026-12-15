using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Time.Testing;
using Mitschnitt.Core.Abstractions;
using Mitschnitt.Core.Claude;
using Mitschnitt.Core.Pipeline;
using Mitschnitt.Core.Pipeline.Steps;
using Mitschnitt.Core.Prompts;
using Mitschnitt.Core.Settings;
using Mitschnitt.Core.Sources;
using Mitschnitt.Core.Storage.Repositories;
using Mitschnitt.Core.Tests.Fakes;
using Mitschnitt.Core.Tests.Storage;

namespace Mitschnitt.Core.Tests.Pipeline;

/// <summary>Überblicks-Lauf von der Vorprüfung bis zur Einordnung, neben den Schritten des Podcast-Laufs.</summary>
public sealed class OverviewRunTests : TempDatabase
{
    private readonly FakeTimeProvider _time = new(T0);
    private readonly SettingsStore _settings;
    private readonly FakeClaudeRunner _runner = new();
    private readonly RecordingNotifier _notifier = new();
    private readonly FailingCheck _check = new();
    private readonly PodcastOnlyStep _podcastOnly = new();
    private readonly List<string> _articles = ["eins", "zwei"];
    private readonly long _channel;
    private readonly FakeSource _source;

    public OverviewRunTests()
    {
        _settings = new SettingsStore(Path.Combine(Path.GetDirectoryName(Database.Path)!, "settings.json"));
        _settings.Save(new AppSettings { OnboardingCompleted = true });
        _channel = Database.AddChannel("KI");
        Sources.Add(new Source { Type = SourceType.Feed, Value = "https://a.example/feed", Label = "A" });
        _source = new FakeSource([SourceType.Feed], source => new SourceFetchResult(
            [.. _articles.Select(a => new Finding
            {
                SourceId = source.Id, ExternalId = a, Url = $"https://a.example/{a}", Title = a, FetchPath = FetchPath.Direct, FirstSeenAt = _time.GetUtcNow(),
                Text = "Ein ausreichend langer Anriss, aus dem sich ein Satz belegen lässt.",
            })], null));
        _runner.RespondWith(Score);
    }

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private RunRepository Runs => new(Database);

    private SourceRepository Sources => new(Database);

    private CandidateRepository Candidates => new(Database);

    private FindingRepository Findings => new(Database);

    private RunCheckpointStore Checkpoints => new(new RunStepRepository(Database), _time);

    private ClaudeOutcome Score(ClaudeRequest request)
    {
        var items = Regex.Matches(request.Prompt, @"Meldung (\d+)[ :(]").Select(m => m.Groups[1].Value).Distinct()
            .Select(id => $$"""{"id":{{id}},"kind":"TOOL","sentence":"Ein Satz.","channels":[{"channelId":{{_channel}},"score":80,"interestIds":[]}]}""");
        return FakeClaudeRunner.Ok($$"""{"items":[{{string.Join(",", items)}}]}""");
    }

    private async Task<Run> RunAsync(RunKind kind = RunKind.Overview)
    {
        var scopes = Database.Scopes(_settings, _time);
        IRunStep[] steps =
        [
            new PrecheckStep(_settings, _check, new Network(), new ChannelRepository(Database)),
            new CollectDirectStep(Sources, Findings, [_source], null, _time, scopes: scopes),
            new MergeStep(Sources, Findings, Candidates, new TipRepository(Database), scopes, _time),
            new PrefilterStep(_settings, scopes, Candidates, Findings, new ChannelItemRepository(Database), new InterestRepository(Database),
                new RatingRepository(Database), new EpisodeTopicRepository(Database), _runner, new PromptLibrary(),
                Path.Combine(Path.GetDirectoryName(Database.Path)!, "prefilter"), _time),
            _podcastOnly,
        ];
        var launcher = new RunLauncher(
            new RunOrchestrator(steps, Runs, Checkpoints, new RunLock(Runs), new ProgressReporter(), time: _time, notifier: _notifier),
            Runs, _settings, _time, channels: new ChannelRepository(Database));
        Assert.True(launcher.TryStart(RunTrigger.Manual, kind));
        await launcher.Completion.WaitAsync(TimeSpan.FromSeconds(60), Token);
        _time.Advance(TimeSpan.FromMinutes(1));
        return Runs.GetLatest()!;
    }

    [Fact]
    public async Task Sammelt_und_ordnet_ein_ohne_Folge_Probeaufruf_oder_Benachrichtigung()
    {
        var run = await RunAsync();

        Assert.Equal((RunKind.Overview, RunStatus.Succeeded), (run.Kind, run.Status));
        Assert.Equal(0, _podcastOnly.Executions);
        Assert.Equal(0, _check.Calls);
        Assert.Equal(ClaudeTools.None, Assert.Single(_runner.Requests).Tools);
        Assert.Equal("haiku", _runner.Requests[0].Model);
        Assert.Empty(_notifier.Shown);
        Assert.All(Candidates.ListByRun(run.Id), c => Assert.Equal((CandidateStatus.Scored, "Ein Satz."), (c.Status, c.Sentence)));
        Assert.Equal(2, Candidates.ListByRun(run.Id).Count);
    }

    [Fact]
    public async Task Ohne_Neues_kein_Aufruf_und_der_Podcast_Lauf_bewertet_nicht_erneut()
    {
        await RunAsync();
        var second = await RunAsync();

        Assert.Equal(RunStatus.Succeeded, second.Status);
        Assert.Single(_runner.Requests);

        _check.Ok = true;
        _articles.Add("drei");
        var podcast = await RunAsync(RunKind.Podcast);

        Assert.Equal(1, _podcastOnly.Executions);
        Assert.Equal(2, _runner.Requests.Count);
        Assert.Single(Regex.Matches(_runner.Requests[1].Prompt, "<quelle id=\"candidate:"));
        using var merge = JsonDocument.Parse(Checkpoints.Get(podcast.Id, PipelineSteps.Merge)!.Output!);
        Assert.Equal(3, merge.RootElement.GetProperty("candidates").GetArrayLength());
    }

    [Fact]
    public async Task Abo_Limit_beendet_den_Lauf_mit_Hinweis_statt_Pause()
    {
        _runner.RespondWith(_ => FakeClaudeRunner.Failure(ClaudeOutcomeKind.UsageLimit));

        var run = await RunAsync();

        Assert.Equal(RunStatus.Partial, run.Status);
        Assert.Contains(RunOrchestrator.OverviewLimitNote, RunNotes.Read(run.Notes));
        Assert.Null(Runs.GetActive());
        Assert.Empty(_notifier.Shown);
        Assert.DoesNotContain(Checkpoints.List(run.Id), c => c.Status is RunStepStatus.Paused or RunStepStatus.Running);

        // Der nächste Lauf ordnet den Rest ein.
        _runner.RespondWith(Score);
        Assert.Equal(RunStatus.Succeeded, (await RunAsync()).Status);
        Assert.All(Candidates.ListByRun(run.Id), c => Assert.Equal(CandidateStatus.Scored, c.Status));
    }

    [Fact]
    public async Task Tagesobergrenze_laesst_den_Rest_liegen_und_gilt_je_Kalendertag()
    {
        _settings.Save(_settings.Load() with { Overview = new OverviewSettings { MaxClassificationsPerDay = 1 } });

        var run = await RunAsync();
        Assert.Equal([CandidateStatus.New, CandidateStatus.Scored], Candidates.ListByRun(run.Id).Select(c => c.Status).Order());
        using (var output = JsonDocument.Parse(Checkpoints.Get(run.Id, PipelineSteps.Prefilter)!.Output!))
        {
            Assert.Equal(1, output.RootElement.GetProperty("waiting").GetInt32());
        }

        await RunAsync();
        Assert.Single(_runner.Requests);

        _time.Advance(TimeSpan.FromDays(1));
        await RunAsync();
        Assert.Equal(2, _runner.Requests.Count);
        Assert.All(Candidates.ListByRun(run.Id), c => Assert.Equal(CandidateStatus.Scored, c.Status));
    }

    [Fact]
    public async Task Pausierter_Kanal_sammelt_nichts_und_ohne_aktiven_endet_der_Lauf_leer()
    {
        var channels = new ChannelRepository(Database);
        channels.Update(channels.Get(_channel)! with { Active = false });

        var run = await RunAsync();

        Assert.Equal(RunStatus.Nothing, run.Status);
        Assert.Contains(PrecheckStep.NoChannel, RunNotes.Read(run.Notes));
        Assert.Empty(_source.Calls);

        // Ein anderer aktiver Kanal bekommt nichts von einer Quelle, die nur dem pausierten gehört.
        Database.AddChannel("Anderer");
        new SourceChannelRepository(Database).SetForSource(Sources.List()[0].Id, [_channel]);
        await RunAsync();
        Assert.Empty(_source.Calls);
    }

    [Fact]
    public async Task Nur_mit_Suchauftrag_sucht_der_Ueberblick_nicht_und_scheitert_auch_nicht()
    {
        Sources.Delete(Sources.List()[0].Id);
        var channels = new ChannelRepository(Database);
        channels.Update(channels.Get(_channel)! with { SearchEnabled = true });

        var run = await RunAsync();

        Assert.Equal(RunStatus.Succeeded, run.Status);
        Assert.Empty(_runner.Requests);
    }

    [Fact]
    public async Task Tipps_bleiben_fuer_die_Folge_liegen_und_geben_dort_Vorrang()
    {
        await RunAsync();
        var tips = new TipRepository(Database);
        tips.Add(new Tip { Url = "https://a.example/eins", CreatedAt = T0 });

        await RunAsync();
        Assert.All(Candidates.ListFresh(CandidateStatus.Scored, T0.AddDays(-1)), c => Assert.Equal(CandidateOrigin.Auto, c.Origin));

        _check.Ok = true;
        var podcast = await RunAsync(RunKind.Podcast);
        var tip = Candidates.GetByTopicKey("https://a.example/eins")!;
        Assert.Equal((CandidateOrigin.Tip, CandidateStatus.Scored), (tip.Origin, tip.Status));
        Assert.Contains($"{tip.Id}", Checkpoints.Get(podcast.Id, PipelineSteps.Merge)!.Output!, StringComparison.Ordinal);
        Assert.Single(_runner.Requests);
    }

    private sealed class Network : INetworkStatus
    {
        public bool IsAvailable => true;
    }

    private sealed class FailingCheck : IClaudeCheck
    {
        public int Calls { get; private set; }

        public bool Ok { get; set; }

        public Task<ClaudeCheck> CheckAsync(string? profile, CancellationToken cancellationToken)
        {
            Calls++;
            return Task.FromResult(new ClaudeCheck { Ok = Ok, Status = Ok ? "Ok" : "Auth", Profile = "standard", Version = "1", Message = "x" });
        }
    }

    /// <summary>Schritt mit der Vorgabe „nur Podcast-Lauf“.</summary>
    private sealed class PodcastOnlyStep : IRunStep
    {
        public string Name => PipelineSteps.Select;

        public int Executions { get; private set; }

        public Task<StepResult> ExecuteAsync(RunStepContext context, CancellationToken cancellationToken)
        {
            Executions++;
            return Task.FromResult(StepResult.Done());
        }
    }
}
