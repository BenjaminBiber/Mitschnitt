using System.Text.Json;
using Microsoft.Extensions.Time.Testing;
using Mitschnitt.Core.Overview;
using Mitschnitt.Core.Pipeline;
using Mitschnitt.Core.Pipeline.Steps;
using Mitschnitt.Core.Settings;
using Mitschnitt.Core.Speech;
using Mitschnitt.Core.Storage.Repositories;
using Mitschnitt.Core.Tests.Storage;

namespace Mitschnitt.Core.Tests.Pipeline;

public sealed class SelectStepTests : TempDatabase
{
    private readonly FakeTimeProvider _time = new(T0);
    private readonly SettingsStore _settings = new(Path.Combine(Path.GetTempPath(), "mitschnitt-tests", Guid.NewGuid().ToString("N"), "settings.json"));
    private readonly List<(CandidateOrigin Origin, int Score, CandidateKind Kind)> _toMerge = [];
    private Action<RunStepContext>? _afterMerge;
    private bool _sentences;
    private readonly Dictionary<int, long> _interests = [];
    private readonly Dictionary<int, long> _channels = [];
    private readonly long _channel;

    public SelectStepTests() => _channel = Database.AddChannel();

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private RunRepository Runs => new(Database);

    private CandidateRepository Candidates => new(Database);

    private FindingRepository Findings => new(Database);

    private EpisodeRepository Episodes => new(Database);

    private EpisodeTopicRepository EpisodeTopics => new(Database);

    private RunCheckpointStore Checkpoints => new(new RunStepRepository(Database), _time);

    private async Task<(RunStartResult Result, List<long> Ids)> RunAsync()
    {
        var ids = new List<long>();
        var merge = new DummyStep(PipelineSteps.Merge, (context, _) =>
        {
            foreach (var (origin, score, kind) in _toMerge)
            {
                var id = Candidates.Add(new Candidate { TopicKey = $"key:{Guid.NewGuid():N}", RunId = context.RunId, Kind = kind, Origin = origin });
                var channel = _channels.GetValueOrDefault(ids.Count, _channel);
                var interests = _interests.TryGetValue(ids.Count, out var interest) ? new[] { interest } : [];
                Candidates.SetClassification(Candidates.Get(id)! with
                {
                    Score = score, InterestIds = IdList.Format(interests), ScoredAt = T0, ScoredRunId = context.RunId, Sentence = _sentences ? "Was passiert ist." : null, ScoredChannelIds = [channel],
                });
                if (origin != CandidateOrigin.Tip)
                {
                    new ChannelItemRepository(Database).Upsert(new ChannelItem
                    {
                        ChannelId = channel, CandidateId = id, Score = score, InterestIds = interests, ScoredAt = T0,
                    });
                }

                var findingId = Findings.AddIfNew(new Finding
                {
                    ExternalId = $"ext:{id}", Url = $"https://example.com/{id}", Title = $"Thema {id}", Text = "Text",
                    FetchPath = FetchPath.Tip, FirstSeenAt = T0.AddMinutes(ids.Count),
                })!.Value;
                Findings.AssignCandidate(findingId, id);
                ids.Add(id);
            }

            _afterMerge?.Invoke(context);
            return Task.FromResult(StepResult.Done(JsonSerializer.Serialize(new { candidates = ids, tips = 0 })));
        });
        var select = new SelectStep(_settings, Candidates, Findings,
            new ChannelRanking(Candidates, Findings, new ChannelItemRepository(Database), new InterestRepository(Database)), Database.Scopes(_settings, _time), Episodes, EpisodeTopics,
            new CharacterBudget(new UsageLedgerRepository(Database), _time, TimeZoneInfo.Utc), _time);
        var analyze = new DummyStep(PipelineSteps.Analyze, (_, _) => Task.FromResult(StepResult.Done()));
        var finalize = new DummyStep(PipelineSteps.Finalize, (_, _) => Task.FromResult(StepResult.Done()));
        var orchestrator = new RunOrchestrator([merge, select, analyze, finalize],Runs, Checkpoints, new RunLock(Runs), new ProgressReporter(), time: _time);
        var result = await orchestrator.StartAsync(new RunRequest { Trigger = RunTrigger.Manual, CollectSince = T0.AddDays(-7) }, Token)
            .WaitAsync(TimeSpan.FromSeconds(10), Token);
        return (result, ids);
    }

    [Theory]
    [InlineData(0, 0, EpisodeKind.Nothing)]
    [InlineData(0, 4, EpisodeKind.Short)]
    [InlineData(2, 3, EpisodeKind.Short)]
    [InlineData(3, 0, EpisodeKind.Full)]
    public void KindFollowsDeepTopics(int deep, int briefs, EpisodeKind expected) => Assert.Equal(expected, SelectStep.KindFor(deep, briefs));

    [Fact]
    public async Task CreatesFullEpisodeWithTipFirst()
    {
        _toMerge.Add((CandidateOrigin.Auto, 90, CandidateKind.Tool));
        _toMerge.Add((CandidateOrigin.Auto, 80, CandidateKind.Model));
        _toMerge.Add((CandidateOrigin.Auto, 40, CandidateKind.Tool));
        _toMerge.Add((CandidateOrigin.Tip, 0, CandidateKind.Other));
        _channels[1] = Database.AddChannel("Zweiter");

        var (result, ids) = await RunAsync();

        var episode = Episodes.GetByRun(result.RunId!.Value)!;
        Assert.Equal(EpisodeKind.Full, episode.Kind);
        var topics = EpisodeTopics.ListByEpisode(episode.Id).OrderBy(t => t.Position).ToList();
        Assert.Equal([ids[3], ids[0], ids[1]], topics.Select(t => t.CandidateId!.Value));
        Assert.True(topics[0].IsMain);
        Assert.True(topics[0].IsTip);
        Assert.Equal($"Thema {ids[0]}", topics[1].Title);
        Assert.All(topics, t => Assert.Equal(CandidateStatus.Selected, Candidates.Get(t.CandidateId!.Value)!.Status));
        Assert.Equal(CandidateStatus.Scored, Candidates.Get(ids[2])!.Status);

        using var output = JsonDocument.Parse(Checkpoints.Get(result.RunId.Value, PipelineSteps.Select, "")!.Output!);
        Assert.Equal("FULL", output.RootElement.GetProperty("kind").GetString());
        Assert.Equal(6200, output.RootElement.GetProperty("chars").GetInt32());
    }

    [Fact]
    public async Task CreatesShortEpisodeForTwoTopics()
    {
        _toMerge.Add((CandidateOrigin.Auto, 90, CandidateKind.Tool));
        _toMerge.Add((CandidateOrigin.Auto, 70, CandidateKind.Showcase));

        var (result, _) = await RunAsync();

        var episode = Episodes.GetByRun(result.RunId!.Value)!;
        Assert.Equal(EpisodeKind.Short, episode.Kind);
        Assert.Contains(EpisodeTopics.ListByEpisode(episode.Id), t => t.IsShowcase);
    }

    [Fact]
    public async Task CreatesNothingEpisodeWithoutTopics()
    {
        _toMerge.Add((CandidateOrigin.Auto, 30, CandidateKind.Tool));

        var (result, _) = await RunAsync();

        var episode = Episodes.GetByRun(result.RunId!.Value)!;
        Assert.Equal(EpisodeKind.Nothing, episode.Kind);
        Assert.Equal(SelectStep.NothingTitle, episode.Title);
        Assert.Empty(EpisodeTopics.ListByEpisode(episode.Id));
        Assert.Equal(RunStatus.Nothing, Runs.Get(result.RunId.Value)!.Status);
    }

    [Fact]
    public async Task ReusesEpisodeOnContinuation()
    {
        _toMerge.Add((CandidateOrigin.Auto, 90, CandidateKind.Tool));
        _toMerge.Add((CandidateOrigin.Auto, 85, CandidateKind.Tool));
        long earlier = 0;
        _afterMerge = context =>
        {
            // Stand nach einem Abbruch mitten in SELECT: Folge mit einem Thema angelegt.
            earlier = Episodes.Add(new Episode { RunId = context.RunId, Kind = EpisodeKind.Short, Title = "", Hook = "", Script = "{}", CreatedAt = T0 });
            var candidate = Candidates.ListByRun(context.RunId).OrderByDescending(c => c.Score).Last();
            EpisodeTopics.Add(new EpisodeTopic { EpisodeId = earlier, CandidateId = candidate.Id, Position = 1, IsMain = true, Title = "t", Summary = "", Facts = "[]" });
        };

        var (result, ids) = await RunAsync();

        var episode = Episodes.GetByRun(result.RunId!.Value)!;
        Assert.Equal(earlier, episode.Id);
        Assert.Equal([ids[1]], EpisodeTopics.ListByEpisode(episode.Id).Select(t => t.CandidateId!.Value));
        Assert.Equal(CandidateStatus.Selected, Candidates.Get(ids[1])!.Status);
        Assert.Equal(CandidateStatus.Scored, Candidates.Get(ids[0])!.Status);
    }

    [Fact]
    public async Task BudgetLimitsTopics()
    {
        // Restkontingent 1000 Credits, 10 Läufe im März → floor(1000 × 0,95 / 10 / 0,4) = 237 Zeichen → kein Platz.
        new UsageLedgerRepository(Database).Add(new UsageEntry
        {
            Service = UsageService.Elevenlabs, Month = "2026-03", Amount = 55000, Kind = UsageEntryKind.Booked, Detail = "x", At = T0,
        });
        _toMerge.Add((CandidateOrigin.Auto, 90, CandidateKind.Tool));

        var (result, _) = await RunAsync();

        Assert.Equal(EpisodeKind.Nothing, Episodes.GetByRun(result.RunId!.Value)!.Kind);
        Assert.NotNull(Checkpoints.Get(result.RunId.Value, PipelineSteps.Select, SelectStep.BudgetItem));
    }

    [Fact]
    public async Task BuildsBlocksWithBriefsPerChannel()
    {
        _sentences = true;
        var farm = Database.AddChannel("Hof", ChannelPriority.High);
        var garden = Database.AddChannel("Garten", ChannelPriority.Low);
        Add(_channel, 90);
        Add(_channel, 85);
        Add(farm, 66);
        Add(farm, 64);
        Add(farm, 62);
        Add(garden, 95);

        var (result, ids) = await RunAsync();

        var topics = EpisodeTopics.ListByEpisode(Episodes.GetByRun(result.RunId!.Value)!.Id);
        Assert.Equal([2, 3, 4, 0, 1, 5], topics.Select(t => ids.IndexOf(t.CandidateId!.Value)));
        Assert.Equal(["Hof", "Hof", "Hof", "Testkanal", "Testkanal", "Garten"], topics.Select(t => t.ChannelName));
        Assert.Equal(farm, topics[0].ChannelId);
        Assert.Equal([2, 3, 0], topics.Where(t => t.Depth == TopicDepth.Deep).Select(t => ids.IndexOf(t.CandidateId!.Value)));
        Assert.All(topics.Where(t => t.Depth == TopicDepth.Brief), t =>
        {
            Assert.Equal("Was passiert ist.", t.Summary);
            Assert.Equal($"[\"https://example.com/{t.CandidateId}\"]", t.SourceUrls);
            Assert.Equal(CandidateStatus.Selected, Candidates.Get(t.CandidateId!.Value)!.Status);
        });
        using var output = JsonDocument.Parse(Checkpoints.Get(result.RunId.Value, PipelineSteps.Select, "")!.Output!);
        Assert.Equal(3, output.RootElement.GetProperty("topics").GetArrayLength());
        Assert.Equal(3, output.RootElement.GetProperty("briefs").GetArrayLength());
    }

    [Fact]
    public async Task NamesChannelsThatFoundNoPlace()
    {
        _settings.Save(new AppSettings { MaxTopics = 1, ShowcaseSlots = 0, MaxBriefs = 0 });
        Add(_channel, 90);
        Add(Database.AddChannel("Hof"), 80);
        Add(Database.AddChannel("Leer"), 20);

        var (result, _) = await RunAsync();

        Assert.Equal(["Hof"], Episodes.GetByRun(result.RunId!.Value)!.MissingChannels);
    }

    [Fact]
    public async Task ItemInSeveralChannelsBelongsToTheStrongestOne()
    {
        var farm = Database.AddChannel("Hof", ChannelPriority.High);
        Add(_channel, 80);
        _afterMerge = context => new ChannelItemRepository(Database).Upsert(new ChannelItem
        {
            ChannelId = farm, CandidateId = Candidates.ListByRun(context.RunId)[0].Id, Score = 65, ScoredAt = T0,
        });

        var (result, _) = await RunAsync();

        var topic = Assert.Single(EpisodeTopics.ListByEpisode(Episodes.GetByRun(result.RunId!.Value)!.Id));
        Assert.Equal("Hof", topic.ChannelName);
    }

    [Fact]
    public async Task MinimumScoreAndPauseApplyPerChannel()
    {
        var channels = new ChannelRepository(Database);
        var strict = Database.AddChannel("Streng");
        channels.Update(channels.Get(strict)! with { MinScore = 90 });
        var paused = Database.AddChannel("Pause", active: false);
        Add(strict, 89);
        Add(strict, 91);
        Add(paused, 99);

        Assert.Equal([1], await ChosenAsync());
    }

    private void Add(long channel, int score, bool selected = true)
    {
        var index = _toMerge.Count;
        _channels[index] = channel;
        _interests[index] = new InterestRepository(Database).Add(new Interest { ChannelId = channel, Name = $"Thema {index}", Selected = selected });
        _toMerge.Add((CandidateOrigin.Auto, score, CandidateKind.Tool));
    }

    private async Task<SortedSet<int>> ChosenAsync()
    {
        var (result, ids) = await RunAsync();
        var episode = Episodes.GetByRun(result.RunId!.Value)!;
        return [.. EpisodeTopics.ListByEpisode(episode.Id).Select(t => ids.IndexOf(t.CandidateId!.Value))];
    }
}
