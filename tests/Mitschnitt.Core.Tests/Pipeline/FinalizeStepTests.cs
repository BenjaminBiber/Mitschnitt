using Microsoft.Extensions.Time.Testing;
using Mitschnitt.Core.Delivery;
using Mitschnitt.Core.Pipeline;
using Mitschnitt.Core.Pipeline.Steps;
using Mitschnitt.Core.Settings;
using Mitschnitt.Core.Storage.Repositories;
using Mitschnitt.Core.Tests.Fakes;
using Mitschnitt.Core.Tests.Speech;
using Mitschnitt.Core.Tests.Storage;

namespace Mitschnitt.Core.Tests.Pipeline;

public sealed class FinalizeStepTests : TempDatabase, IDisposable
{
    private const string Title = "Claude Code: Skills/Agents";
    private const string ExportName = "Mitschnitt 2026-03-01 – Claude Code Skills Agents.mp3";

    private readonly FakeTimeProvider _time = new(T0);
    private readonly string _root = Path.Combine(Path.GetTempPath(), "mitschnitt-tests", Guid.NewGuid().ToString("N"));
    private readonly SettingsStore _settings;
    private readonly RecordingNotifier _notifier = new();
    private long _episodeId;
    private long _candidateId;
    private long _tipId;

    public FinalizeStepTests()
    {
        _settings = new SettingsStore(Path.Combine(_root, "settings.json"));
        _settings.Save(_settings.Load() with { OutputFolder = Output });
    }

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private string Media => Path.Combine(_root, "media");

    private string Output => Path.Combine(_root, "Podcasts");

    private RunRepository Runs => new(Database);

    private EpisodeRepository Episodes => new(Database);

    private CandidateRepository Candidates => new(Database);

    private TipRepository Tips => new(Database);

    void IDisposable.Dispose()
    {
        if (Directory.Exists(_root))
        {
            Directory.Delete(_root, recursive: true);
        }

        Dispose();
    }

    private DummyStep Select(bool withTopic = true, bool withAudio = true, StepResultKind kind = StepResultKind.Done) =>
        new(PipelineSteps.Select, (context, _) =>
        {
            _episodeId = Episodes.Add(new Episode
            {
                RunId = context.RunId, Kind = withTopic ? EpisodeKind.Short : EpisodeKind.Full, Title = Title, Hook = "", Script = "{}", CreatedAt = T0,
            });
            if (withTopic)
            {
                _candidateId = Candidates.Add(new Candidate { TopicKey = "skills", RunId = context.RunId, Kind = CandidateKind.Tool, Origin = CandidateOrigin.Tip });
                Candidates.SetStatus(_candidateId, CandidateStatus.Selected);
                _tipId = Tips.Add(new Tip { Url = "https://example.com/tipp", CreatedAt = T0 });
                var findings = new FindingRepository(Database);
                var findingId = findings.AddIfNew(new Finding
                {
                    ExternalId = MergeStep.TipExternalId(_tipId), Url = "https://example.com/tipp", Title = "Tipp", Text = "", FetchPath = FetchPath.Tip, FirstSeenAt = T0,
                })!.Value;
                findings.AssignCandidate(findingId, _candidateId);
                new EpisodeTopicRepository(Database).Add(new EpisodeTopic
                {
                    EpisodeId = _episodeId, CandidateId = _candidateId, Position = 0, IsMain = true, IsTip = true, Title = "Skills", Summary = "", Facts = "[]",
                });
            }

            if (withAudio)
            {
                Directory.CreateDirectory(Path.Combine(Media, "episodes"));
                File.WriteAllBytes(Path.Combine(Media, "episodes", $"{_episodeId}.mp3"), Mp3Fixture.Frames(3, 0x33));
                Episodes.SetAudio(_episodeId, $"episodes/{_episodeId}.mp3", AudioVoice.Elevenlabs, 372);
            }

            return Task.FromResult(kind == StepResultKind.Nothing ? StepResult.Nothing() : StepResult.Done());
        });

    private Task<RunStartResult> RunAsync(params IRunStep[] steps) => RunAsync([], steps);

    private async Task<RunStartResult> RunAsync(IEpisodeDelivery[] deliveries, params IRunStep[] steps)
    {
        var finalize = new FinalizeStep(_settings, Episodes, new EpisodeTopicRepository(Database), Candidates, new FindingRepository(Database), Tips,
            _notifier, Media, _time, deliveries);
        var orchestrator = new RunOrchestrator([.. steps, finalize], Runs, new RunCheckpointStore(new RunStepRepository(Database), _time),
            new RunLock(Runs), new ProgressReporter(), time: _time);
        return await orchestrator.StartAsync(new RunRequest { Trigger = RunTrigger.Manual, CollectSince = T0.AddDays(-7) }, Token)
            .WaitAsync(TimeSpan.FromSeconds(10), Token);
    }

    [Fact]
    public async Task Zustellung_laeuft_nach_dem_Export_und_ihr_Hinweis_macht_den_Lauf_teilweise()
    {
        var delivery = new RecordingDelivery("Telegram: Folge nicht gesendet – Telegram ist nicht erreichbar.", Output);

        var result = await RunAsync([delivery], Select());

        Assert.Equal(RunStatus.Partial, result.FinalStatus);
        Assert.Equal([_episodeId], delivery.Episodes);
        Assert.True(delivery.ExportedBefore);
        var notification = Assert.Single(_notifier.Shown);
        Assert.Contains("1 Hinweis: Telegram: Folge nicht gesendet", notification.Message);
    }

    [Fact]
    public async Task Flaute_wird_ebenfalls_zugestellt()
    {
        var delivery = new RecordingDelivery(null, Output);

        var result = await RunAsync([delivery], Select(withTopic: false, withAudio: false, kind: StepResultKind.Nothing));

        Assert.Equal([_episodeId], delivery.Episodes);
        Assert.NotEqual(RunStatus.Failed, result.FinalStatus);
    }

    /// <summary>Merkt sich die zugestellten Folgen und ob die Kopie im Ausgabeordner da schon lag.</summary>
    private sealed class RecordingDelivery(string? note, string exportFolder) : IEpisodeDelivery
    {
        public List<long> Episodes { get; } = [];

        public bool ExportedBefore { get; private set; }

        public Task<string?> DeliverAsync(long episodeId, CancellationToken cancellationToken)
        {
            Episodes.Add(episodeId);
            ExportedBefore = Directory.Exists(exportFolder) && Directory.EnumerateFiles(exportFolder).Any();
            return Task.FromResult(note);
        }
    }

    [Fact]
    public async Task ExportsWithId3TitleCoversCandidatesTakesTipsAndNotifies()
    {
        var result = await RunAsync(Select());

        Assert.Equal(RunStatus.Succeeded, result.FinalStatus);
        var path = Path.Combine(Output, ExportName);
        var exported = File.ReadAllBytes(path);
        Assert.Equal(Title, Id3Tag.ReadTitle(exported));
        Assert.Equal(Mp3Fixture.Frames(3, 0x33), exported[^(3 * Mp3Fixture.FrameLength)..]);
        var episode = Episodes.Get(_episodeId)!;
        Assert.Equal(ExportStatus.Exported, episode.ExportStatus);
        Assert.Equal(path, episode.ExportPath);
        Assert.Equal(CandidateStatus.Covered, Candidates.Get(_candidateId)!.Status);
        var tip = Tips.Get(_tipId)!;
        Assert.Equal(TipStatus.Taken, tip.Status);
        Assert.Equal(_episodeId, tip.EpisodeId);
        var notification = Assert.Single(_notifier.Shown);
        Assert.Equal($"Neue Folge: {Title} (6:12)", notification.Message);
        Assert.Equal($"/episodes/{_episodeId}", notification.Route);
    }

    [Fact]
    public async Task NeverOverwritesOrDeletesInOutputFolder()
    {
        Directory.CreateDirectory(Output);
        File.WriteAllText(Path.Combine(Output, ExportName), "ältere Folge");
        File.WriteAllText(Path.Combine(Output, "fremd.txt"), "bleibt");

        var result = await RunAsync(Select());

        Assert.Equal(RunStatus.Succeeded, result.FinalStatus);
        Assert.Equal("ältere Folge", File.ReadAllText(Path.Combine(Output, ExportName)));
        Assert.Equal("bleibt", File.ReadAllText(Path.Combine(Output, "fremd.txt")));
        Assert.True(File.Exists(Path.Combine(Output, "Mitschnitt 2026-03-01 – Claude Code Skills Agents (2).mp3")));
        Assert.Equal(3, Directory.GetFiles(Output).Length);
    }

    [Fact]
    public async Task FailedExportEndsPartialAndKeepsEpisode()
    {
        // Der Ausgabeordner ist eine Datei und damit nicht beschreibbar.
        Directory.CreateDirectory(_root);
        File.WriteAllText(Output, "kein Ordner");

        var result = await RunAsync(Select());

        Assert.Equal(RunStatus.Partial, result.FinalStatus);
        var episode = Episodes.Get(_episodeId)!;
        Assert.Equal(ExportStatus.Failed, episode.ExportStatus);
        Assert.StartsWith("Kopie in den Ausgabeordner fehlgeschlagen", episode.Notes, StringComparison.Ordinal);
        Assert.NotNull(episode.AudioFile);
        Assert.Contains(RunNotes.Read(Runs.Get(result.RunId!.Value)!.Notes), n => n.StartsWith("Kopie in den Ausgabeordner", StringComparison.Ordinal));
        Assert.Equal("Folge fertig", Assert.Single(_notifier.Shown).Title);
        Assert.Equal("kein Ordner", File.ReadAllText(Output));
    }

    [Fact]
    public async Task EpisodeWithoutAudioIsNotExported()
    {
        var result = await RunAsync(Select(withAudio: false));

        Assert.Equal(RunStatus.Succeeded, result.FinalStatus);
        Assert.False(Directory.Exists(Output));
        Assert.Null(Episodes.Get(_episodeId)!.ExportStatus);
        Assert.Equal($"Neue Folge: {Title} (nur Text)", Assert.Single(_notifier.Shown).Message);
    }

    [Fact]
    public async Task NothingRunEndsWithNothingAndNotifies()
    {
        var result = await RunAsync(Select(withTopic: false, withAudio: false, kind: StepResultKind.Nothing), new DummyStep(PipelineSteps.Speech));

        Assert.Equal(RunStatus.Nothing, result.FinalStatus);
        var episode = Episodes.Get(_episodeId)!;
        Assert.Equal(EpisodeKind.Nothing, episode.Kind);
        Assert.Equal(SelectStep.NothingTitle, episode.Title);
        Assert.False(Directory.Exists(Output));
        var notification = Assert.Single(_notifier.Shown);
        Assert.Equal("Diesmal nichts Berichtenswertes", notification.Message);
        Assert.Equal($"/episodes/{_episodeId}", notification.Route);
    }
}
