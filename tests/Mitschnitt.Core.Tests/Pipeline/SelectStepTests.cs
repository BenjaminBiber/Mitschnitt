using System.Text.Json;
using Microsoft.Extensions.Time.Testing;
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
    private readonly Dictionary<int, string> _interestIds = [];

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
                Candidates.SetPrefilter(id, score, kind, _interestIds.GetValueOrDefault(ids.Count, "[]"), null, CandidateStatus.Scored, null);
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
        var select = new SelectStep(_settings, Candidates, Findings, new InterestRepository(Database), Episodes, EpisodeTopics,
            new CharacterBudget(new UsageLedgerRepository(Database), _time, TimeZoneInfo.Utc), _time);
        var analyze = new DummyStep(PipelineSteps.Analyze, (_, _) => Task.FromResult(StepResult.Done()));
        var finalize = new DummyStep(PipelineSteps.Finalize, (_, _) => Task.FromResult(StepResult.Done()));
        var orchestrator = new RunOrchestrator([merge, select, analyze, finalize],Runs, Checkpoints, new RunLock(Runs), new ProgressReporter(), time: _time);
        var result = await orchestrator.StartAsync(new RunRequest { Trigger = RunTrigger.Manual, CollectSince = T0.AddDays(-7) }, Token)
            .WaitAsync(TimeSpan.FromSeconds(10), Token);
        return (result, ids);
    }

    [Theory]
    [InlineData(0, EpisodeKind.Nothing)]
    [InlineData(1, EpisodeKind.Short)]
    [InlineData(2, EpisodeKind.Short)]
    [InlineData(3, EpisodeKind.Full)]
    public void KindFollowsTopicCount(int topics, EpisodeKind expected) => Assert.Equal(expected, SelectStep.KindFor(topics));

    [Fact]
    public async Task CreatesFullEpisodeWithTipFirst()
    {
        _toMerge.Add((CandidateOrigin.Auto, 90, CandidateKind.Tool));
        _toMerge.Add((CandidateOrigin.Auto, 80, CandidateKind.Model));
        _toMerge.Add((CandidateOrigin.Auto, 40, CandidateKind.Tool));
        _toMerge.Add((CandidateOrigin.Tip, 0, CandidateKind.Other));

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
    public async Task GivesEachSelectedAreaASlot()
    {
        var interests = new InterestRepository(Database);
        var agrar = interests.Add(new Interest { Name = "Test-Agrar", Area = "agrar", Selected = true });
        var agrarOff = interests.Add(new Interest { Name = "Test-Agrar aus", Area = "agrar", Selected = false });
        for (var score = 95; score > 65; score -= 5)
        {
            // Je ein eigenes Thema, damit die Grenze je Hauptthema nicht greift.
            var ki = interests.Add(new Interest { Name = $"Test-KI {score}", Area = "ki", Selected = true });
            _interestIds[_toMerge.Count] = $"[{ki}]";
            _toMerge.Add((CandidateOrigin.Auto, score, CandidateKind.Tool));
        }

        _interestIds[_toMerge.Count] = $"[{agrarOff}]";
        _toMerge.Add((CandidateOrigin.Auto, 64, CandidateKind.Other));
        _interestIds[_toMerge.Count] = $"[{agrar}]";
        _toMerge.Add((CandidateOrigin.Auto, 62, CandidateKind.Other));

        var (result, ids) = await RunAsync();

        var episode = Episodes.GetByRun(result.RunId!.Value)!;
        var chosen = EpisodeTopics.ListByEpisode(episode.Id).Select(t => t.CandidateId!.Value).ToList();
        Assert.Equal(6, chosen.Count);
        Assert.Contains(ids[7], chosen);
        Assert.DoesNotContain(ids[6], chosen);
    }

    [Fact]
    public async Task ImportantAreaOutranksHigherScores()
    {
        _settings.Save(new AppSettings { MaxTopics = 3, ShowcaseSlots = 0, AreaPriorities = new() { ["agrar"] = AreaPriority.High } });
        var interests = new InterestRepository(Database);
        var ki = interests.Add(new Interest { Name = "Test-KI", Area = "ki", Selected = true });
        var ki2 = interests.Add(new Interest { Name = "Test-KI 2", Area = "ki", Selected = true });
        var agrar = interests.Add(new Interest { Name = "Test-Agrar", Area = "agrar", Selected = true });
        _interestIds[0] = $"[{ki}]";
        _toMerge.Add((CandidateOrigin.Auto, 90, CandidateKind.Tool));
        _interestIds[1] = $"[{ki2}]";
        _toMerge.Add((CandidateOrigin.Auto, 85, CandidateKind.Tool));
        _interestIds[2] = $"[{agrar}]";
        _toMerge.Add((CandidateOrigin.Auto, 66, CandidateKind.Other));
        _interestIds[3] = $"[{agrar}]";
        _toMerge.Add((CandidateOrigin.Auto, 64, CandidateKind.Other));

        var (result, ids) = await RunAsync();

        // Normal käme nur ein Agrar-Thema mit; wichtig heißt zwei Plätze, und das zweite KI-Thema (85) fällt heraus.
        var episode = Episodes.GetByRun(result.RunId!.Value)!;
        var chosen = EpisodeTopics.ListByEpisode(episode.Id).Select(t => t.CandidateId!.Value).ToHashSet();
        Assert.Equal(new HashSet<long> { ids[0], ids[2], ids[3] }, chosen);
    }
}
