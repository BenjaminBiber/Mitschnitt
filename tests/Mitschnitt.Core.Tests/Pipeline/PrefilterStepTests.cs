using System.Text.Json;
using Microsoft.Extensions.Time.Testing;
using Mitschnitt.Core.Claude;
using Mitschnitt.Core.Pipeline;
using Mitschnitt.Core.Pipeline.Steps;
using Mitschnitt.Core.Prompts;
using Mitschnitt.Core.Settings;
using Mitschnitt.Core.Storage.Repositories;
using Mitschnitt.Core.Tests.Fakes;
using Mitschnitt.Core.Tests.Storage;

namespace Mitschnitt.Core.Tests.Pipeline;

public sealed class PrefilterStepTests : TempDatabase
{
    private readonly FakeTimeProvider _time = new(T0);
    private readonly SettingsStore _settings = new(Path.Combine(Path.GetTempPath(), "mitschnitt-tests", Guid.NewGuid().ToString("N"), "settings.json"));
    private readonly string _work = Path.Combine(Path.GetTempPath(), "mitschnitt-tests", Guid.NewGuid().ToString("N"), "prefilter");
    private readonly FakeClaudeRunner _runner = new();
    private readonly List<(CandidateOrigin Origin, string Title)> _toMerge = [];

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private RunRepository Runs => new(Database);

    private CandidateRepository Candidates => new(Database);

    private FindingRepository Findings => new(Database);

    private RunCheckpointStore Checkpoints => new(new RunStepRepository(Database), _time);

    /// <summary>Antwort, die jeden Kandidaten der Anfrage mit <paramref name="score"/> bewertet.</summary>
    private static ClaudeOutcome ScoreAll(ClaudeRequest request, int score, Func<long, string>? extra = null)
    {
        var ids = System.Text.RegularExpressions.Regex.Matches(request.Prompt, @"Kandidat (\d+)[ :(]")
            .Select(m => long.Parse(m.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture)).Distinct();
        var items = ids.Select(id => $$"""{"id":{{id}},"score":{{score}},"kind":"TOOL","interestIds":[]{{extra?.Invoke(id)}},"reason":"r"}""");
        return FakeClaudeRunner.Ok($$"""{"items":[{{string.Join(",", items)}}]}""");
    }

    private async Task<(RunStartResult Result, List<long> Ids)> RunAsync()
    {
        var (running, ids) = Start(new ProgressReporter());
        return (await running.WaitAsync(TimeSpan.FromSeconds(10), Token), ids);
    }

    private (Task<RunStartResult> Running, List<long> Ids) Start(ProgressReporter progress)
    {
        var ids = new List<long>();
        var merge = new DummyStep(PipelineSteps.Merge, (context, _) =>
        {
            foreach (var (origin, title) in _toMerge)
            {
                var id = Candidates.Add(new Candidate
                {
                    TopicKey = $"key:{Guid.NewGuid():N}", RunId = context.RunId, Kind = CandidateKind.Other, Origin = origin,
                });
                var findingId = Findings.AddIfNew(new Finding
                {
                    ExternalId = $"ext:{id}", Url = $"https://example.com/{id}", Title = title, Text = "Text",
                    FetchPath = FetchPath.Tip, FirstSeenAt = T0,
                })!.Value;
                Findings.AssignCandidate(findingId, id);
                ids.Add(id);
            }

            return Task.FromResult(StepResult.Done(JsonSerializer.Serialize(new { candidates = ids, tips = 0 })));
        });
        var prefilter = new PrefilterStep(_settings, Candidates, Findings, new InterestRepository(Database), new RatingRepository(Database),
            new EpisodeTopicRepository(Database), _runner, new PromptLibrary(), _work, _time, blocks: new SourceBlockRepository(Database));
        var orchestrator = new RunOrchestrator([merge, prefilter], Runs, Checkpoints, new RunLock(Runs), progress, time: _time);
        return (orchestrator.StartAsync(new RunRequest { Trigger = RunTrigger.Manual, CollectSince = T0.AddDays(-7) }, Token), ids);
    }

    [Fact]
    public async Task ScoresInBatchesOfSixty()
    {
        for (var i = 0; i < 61; i++)
        {
            _toMerge.Add((CandidateOrigin.Auto, $"Thema {i}"));
        }

        _runner.RespondWith(r => ScoreAll(r, 70));

        var (result, ids) = await RunAsync();

        Assert.Equal(2, _runner.Requests.Count);
        Assert.Equal(60, System.Text.RegularExpressions.Regex.Matches(_runner.Requests[0].Prompt, "<quelle id=\"candidate:").Count);
        Assert.Single(System.Text.RegularExpressions.Regex.Matches(_runner.Requests[1].Prompt, "<quelle id=\"candidate:"));
        Assert.All(_runner.Requests, r => Assert.Equal("haiku", r.Model));
        Assert.All(_runner.Requests, r => Assert.Equal(ClaudeTools.None, r.Tools));
        Assert.NotNull(Checkpoints.Get(result.RunId!.Value, PipelineSteps.Prefilter, "batch:2"));
        Assert.All(ids, id =>
        {
            var candidate = Candidates.Get(id)!;
            Assert.Equal(CandidateStatus.Scored, candidate.Status);
            Assert.Equal(70, candidate.Score);
            Assert.Equal(CandidateKind.Tool, candidate.Kind);
        });
    }

    [Fact]
    public async Task RejectsDuplicatesButNeverTips()
    {
        _toMerge.Add((CandidateOrigin.Auto, "Original"));
        _toMerge.Add((CandidateOrigin.Auto, "Dublette"));
        _toMerge.Add((CandidateOrigin.Tip, "Tipp-Dublette"));
        long first = 0;
        _runner.RespondWith(r => ScoreAll(r, 50, id =>
        {
            if (first == 0)
            {
                first = id;
            }

            return id == first ? "" : $",\"duplicateOfId\":{first}";
        }));

        var (_, ids) = await RunAsync();

        Assert.Equal(CandidateStatus.Scored, Candidates.Get(ids[0])!.Status);
        var duplicate = Candidates.Get(ids[1])!;
        Assert.Equal(CandidateStatus.Rejected, duplicate.Status);
        Assert.Contains(ids[0].ToString(System.Globalization.CultureInfo.InvariantCulture), duplicate.RejectReason);
        Assert.Equal(CandidateStatus.Scored, Candidates.Get(ids[2])!.Status);
    }

    [Fact]
    public async Task RetriesSchemaErrorsTwiceThenScoresZero()
    {
        _toMerge.Add((CandidateOrigin.Auto, "Thema"));
        _runner.RespondWith(_ => FakeClaudeRunner.Failure(ClaudeOutcomeKind.SchemaError));

        var (result, ids) = await RunAsync();

        Assert.Equal(PrefilterStep.Attempts, _runner.Requests.Count);
        var candidate = Candidates.Get(ids[0])!;
        Assert.Equal(CandidateStatus.Scored, candidate.Status);
        Assert.Equal(0, candidate.Score);
        Assert.Equal(RunStatus.Partial, Runs.Get(result.RunId!.Value)!.Status);
    }

    [Fact]
    public async Task SucceedsOnRetryAfterSchemaError()
    {
        _toMerge.Add((CandidateOrigin.Auto, "Thema"));
        _runner.Enqueue(FakeClaudeRunner.Failure(ClaudeOutcomeKind.SchemaError));
        _runner.RespondWith(r => ScoreAll(r, 80));

        var (result, ids) = await RunAsync();

        Assert.Equal(2, _runner.Requests.Count);
        Assert.Equal(80, Candidates.Get(ids[0])!.Score);
        Assert.Equal(RunStatus.Succeeded, Runs.Get(result.RunId!.Value)!.Status);
    }

    [Fact]
    public async Task PromptContainsInterestsRatingsAndCoveredTopics()
    {
        var interests = new InterestRepository(Database);
        var selected = interests.Add(new Interest { Name = "MCP-Server", Selected = true, Weight = 1.3, Area = "ki" });
        interests.Add(new Interest { Name = "Landtechnik", Selected = true, Area = "agrar" });
        var deselected = interests.Add(new Interest { Name = "Bild-KI", Selected = false });
        var oldRun = Runs.Add(new Run { Trigger = RunTrigger.Manual, CollectSince = T0.AddDays(-80), StartedAt = T0.AddDays(-70) });
        Runs.SetStatus(oldRun, RunStatus.Succeeded, T0.AddDays(-70));
        var recentRun = Runs.Add(new Run { Trigger = RunTrigger.Manual, CollectSince = T0.AddDays(-20), StartedAt = T0.AddDays(-10) });
        Runs.SetStatus(recentRun, RunStatus.Succeeded, T0.AddDays(-10));
        AddCoveredTopic(oldRun, T0.AddDays(-70), "Altes Thema");
        var recentTopic = AddCoveredTopic(recentRun, T0.AddDays(-10), "Frisches Thema");
        new RatingRepository(Database).Upsert(new Rating { EpisodeTopicId = recentTopic.TopicId, Value = RatingValue.Up, RatedAt = T0.AddDays(-9) });
        var machineRun = Runs.Add(new Run { Trigger = RunTrigger.Manual, CollectSince = T0.AddDays(-19), StartedAt = T0.AddDays(-9) });
        Runs.SetStatus(machineRun, RunStatus.Succeeded, T0.AddDays(-9));
        var bigMachine = AddCoveredTopic(machineRun, T0.AddDays(-9), "Neuer 18-Meter-Grubber");
        new RatingRepository(Database).Upsert(new Rating
        {
            EpisodeTopicId = bigMachine.TopicId, Value = RatingValue.Down, Reason = "Maschine zu groß\nfür <meinen> Hof", RatedAt = T0.AddDays(-8),
        });
        _toMerge.Add((CandidateOrigin.Auto, "Neues zum frischen Thema"));
        _runner.RespondWith(r => ScoreAll(r, 65, _ => $",\"updateOfCoveredId\":{recentTopic.CandidateId}"));

        var (_, ids) = await RunAsync();

        var prompt = _runner.Requests.Single().Prompt;
        Assert.Contains($"{selected}: MCP-Server – Gewicht 1.3", prompt);
        Assert.Contains($"{deselected}: Bild-KI – abgewählt", prompt);
        Assert.Contains("- Bereich KI: ", prompt);
        Assert.Contains("- Bereich Landwirtschaft: ", prompt);
        Assert.Contains("Gewählte Themen: Landtechnik.", prompt);
        Assert.DoesNotContain("KI-Podcast", prompt);
        Assert.Contains("hoch: Frisches Thema", prompt);
        Assert.Contains("- runter: Neuer 18-Meter-Grubber – Grund: Maschine zu groß für &lt;meinen> Hof", prompt);
        Assert.Contains($"{recentTopic.CandidateId}: Frisches Thema", prompt);
        Assert.DoesNotContain("Altes Thema", prompt);
        Assert.Equal(recentTopic.CandidateId, Candidates.Get(ids[0])!.UpdateOfCandidateId);
    }

    [Fact]
    public async Task UsageLimitPausesTheRun()
    {
        _toMerge.Add((CandidateOrigin.Auto, "Thema"));
        _runner.RespondWith(_ => FakeClaudeRunner.Failure(ClaudeOutcomeKind.UsageLimit));

        var progress = new ProgressReporter();
        var paused = new TaskCompletionSource<RunProgress>(TaskCreationOptions.RunContinuationsAsynchronously);
        progress.Changed += (_, p) =>
        {
            if (p.RunStatus == RunStatus.Paused)
            {
                paused.TrySetResult(p);
            }
        };

        var (_, ids) = Start(progress);
        await paused.Task.WaitAsync(TimeSpan.FromSeconds(10), Token);

        Assert.Equal(RunStatus.Paused, Runs.GetActive()!.Status);
        Assert.Equal(CandidateStatus.New, Candidates.Get(ids[0])!.Status);
    }

    private (long TopicId, long CandidateId) AddCoveredTopic(long runId, DateTimeOffset createdAt, string title)
    {
        var candidateId = Candidates.Add(new Candidate
        {
            TopicKey = $"covered:{title}", RunId = runId, Kind = CandidateKind.Tool, Origin = CandidateOrigin.Auto, Status = CandidateStatus.Covered,
        });
        var episodeId = new EpisodeRepository(Database).Add(new Episode
        {
            RunId = runId, Kind = EpisodeKind.Full, Title = "Folge", Hook = "Hook", Script = "{}", CreatedAt = createdAt,
        });
        var topicId = new EpisodeTopicRepository(Database).Add(new EpisodeTopic
        {
            EpisodeId = episodeId, CandidateId = candidateId, Position = 1, Title = title, Summary = "S",
            Facts = """[{"text":"t","sourceUrl":"https://example.com"}]""",
        });
        return (topicId, candidateId);
    }

    [Fact]
    public async Task Gesperrte_Fundstellen_gehen_nicht_in_den_Prompt()
    {
        // Die Sperre entsteht nach dem Zusammenführen (z. B. während eines angehaltenen Laufs); MERGE ist hier ein Platzhalter.
        _toMerge.Add((CandidateOrigin.Auto, "Gesperrtes Thema"));
        new SourceBlockRepository(Database).Add(new SourceBlock { Kind = SourceBlockKind.Domain, Value = "example.com", CreatedAt = T0 });
        _runner.RespondWith(r => ScoreAll(r, 70));

        var (_, ids) = await RunAsync();

        var prompt = Assert.Single(_runner.Requests).Prompt;
        Assert.Contains($"Kandidat {ids[0]}", prompt, StringComparison.Ordinal);
        Assert.DoesNotContain("https://example.com/", prompt, StringComparison.Ordinal);
        Assert.DoesNotContain("Gesperrtes Thema", prompt, StringComparison.Ordinal);
    }
}
