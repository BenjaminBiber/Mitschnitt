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
    private readonly long _channel;
    private RunKind _kind = RunKind.Podcast;
    private string _text = "Ein ausreichend langer Anriss, aus dem sich ein Satz belegen lässt.";
    private FetchPath _path = FetchPath.Tip;
    private long? _source;

    public PrefilterStepTests() => _channel = Database.AddChannel();

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private RunRepository Runs => new(Database);

    private CandidateRepository Candidates => new(Database);

    private FindingRepository Findings => new(Database);

    private ChannelItemRepository Items => new(Database);

    private RunCheckpointStore Checkpoints => new(new RunStepRepository(Database), _time);

    /// <summary>Antwort, die jede Meldung der Anfrage im Testkanal mit <paramref name="score"/> bewertet.</summary>
    private ClaudeOutcome ScoreAll(ClaudeRequest request, int score, Func<long, string>? extra = null)
    {
        var ids = System.Text.RegularExpressions.Regex.Matches(request.Prompt, @"Meldung (\d+)[ :(]")
            .Select(m => long.Parse(m.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture)).Distinct();
        var items = ids.Select(id => $$"""{"id":{{id}},"kind":"TOOL","channels":[{"channelId":{{_channel}},"score":{{score}},"interestIds":[]}]{{extra?.Invoke(id)}}}""");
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
                    ExternalId = $"ext:{id}", Url = $"https://example.com/{id}", Title = title, Text = _text,
                    SourceId = _source, FetchPath = _path, FirstSeenAt = T0,
                })!.Value;
                Findings.AssignCandidate(findingId, id);
                ids.Add(id);
            }

            return Task.FromResult(StepResult.Done(JsonSerializer.Serialize(new { candidates = ids, tips = 0 })));
        });
        var prefilter = new PrefilterStep(_settings, Database.Scopes(_settings, _time), Candidates, Findings, Items, new InterestRepository(Database), new RatingRepository(Database),
            new EpisodeTopicRepository(Database), _runner, new PromptLibrary(), _work, _time);
        var orchestrator = new RunOrchestrator([merge, prefilter], Runs, Checkpoints, new RunLock(Runs), progress, time: _time);
        return (orchestrator.StartAsync(new RunRequest { Kind = _kind, Trigger = RunTrigger.Manual, CollectSince = T0.AddDays(-7) }, Token), ids);
    }

    [Fact]
    public async Task ScoresInBatches()
    {
        for (var i = 0; i < PrefilterStep.BatchSize + 1; i++)
        {
            _toMerge.Add((CandidateOrigin.Auto, $"Thema {i}"));
        }

        _runner.RespondWith(r => ScoreAll(r, 70));

        var (result, ids) = await RunAsync();

        Assert.Equal(2, _runner.Requests.Count);
        Assert.Equal(PrefilterStep.BatchSize, System.Text.RegularExpressions.Regex.Matches(_runner.Requests[0].Prompt, "<quelle id=\"candidate:").Count);
        Assert.Single(System.Text.RegularExpressions.Regex.Matches(_runner.Requests[1].Prompt, "<quelle id=\"candidate:"));
        Assert.All(_runner.Requests, r => Assert.Equal("haiku", r.Model));
        Assert.All(_runner.Requests, r => Assert.Equal(ClaudeTools.None, r.Tools));
        Assert.NotNull(Checkpoints.Get(result.RunId!.Value, PipelineSteps.Prefilter, "batch:2"));
        Assert.All(ids, id =>
        {
            var candidate = Candidates.Get(id)!;
            Assert.Equal(CandidateStatus.Scored, candidate.Status);
            Assert.Equal(70, candidate.Score);
            Assert.Equal([_channel], candidate.ScoredChannelIds);
            Assert.Equal(70, Assert.Single(Items.ListByCandidate(id)).Score);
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
        Assert.Equal(ids[0], duplicate.DuplicateOfCandidateId);
        Assert.Equal(2, Findings.ListByCandidate(ids[0]).Count);
        Assert.Empty(Items.ListByCandidate(ids[1]));
        Assert.Equal(CandidateStatus.Scored, Candidates.Get(ids[2])!.Status);
    }

    [Fact]
    public async Task RetriesSchemaErrorsTwiceThenLeavesCandidatesOpen()
    {
        _toMerge.Add((CandidateOrigin.Auto, "Thema"));
        _toMerge.Add((CandidateOrigin.Tip, "Tipp"));
        _runner.RespondWith(_ => FakeClaudeRunner.Failure(ClaudeOutcomeKind.SchemaError));

        var (result, ids) = await RunAsync();

        Assert.Equal(PrefilterStep.Attempts, _runner.Requests.Count);
        Assert.Equal(CandidateStatus.New, Candidates.Get(ids[0])!.Status);
        Assert.Equal(CandidateStatus.Scored, Candidates.Get(ids[1])!.Status);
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
        var farm = Database.AddChannel("Hof", perspective: "Praktiker\nim <Nebenerwerb>");
        var selected = interests.Add(new Interest { ChannelId = _channel, Name = "MCP-Server", Selected = true, Weight = 1.3 });
        interests.Add(new Interest { ChannelId = farm, Name = "Landtechnik", Selected = true });
        var deselected = interests.Add(new Interest { ChannelId = _channel, Name = "Bild-KI", Selected = false });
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
        Assert.Contains($"<quelle id=\"channel:{_channel}\">", prompt);
        Assert.Contains($"<quelle id=\"channel:{farm}\">\nName: Hof\nBlickwinkel: Praktiker im &lt;Nebenerwerb>", prompt);
        Assert.Contains(": Landtechnik – Gewicht 1.0", prompt);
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

        var (_, ids) = await RunAsync();

        Assert.Empty(_runner.Requests);
        Assert.Equal(CandidateStatus.New, Candidates.Get(ids[0])!.Status);
    }

    [Fact]
    public async Task Je_Kanal_zaehlen_eigene_Punktzahl_und_eigene_Stichworte()
    {
        var farm = Database.AddChannel("Hof");
        var interests = new InterestRepository(Database);
        var own = interests.Add(new Interest { ChannelId = farm, Name = "Landtechnik", Selected = true });
        var foreign = interests.Add(new Interest { ChannelId = _channel, Name = "Modelle", Selected = true });
        _toMerge.Add((CandidateOrigin.Auto, "KI im Stall"));
        _runner.RespondWith(r => FakeClaudeRunner.Ok($$"""
            {"items":[{"id":{{Candidates.ListByRun(1)[0].Id}},"kind":"TOOL","sentence":"Ein Satz.","channels":[
              {"channelId":{{farm}},"score":88,"interestIds":[{{own}},{{foreign}},{{own}}]},
              {"channelId":{{_channel}},"score":55,"interestIds":[{{foreign}}]},
              {"channelId":999,"score":100,"interestIds":[]}]}]}
            """));

        var (_, ids) = await RunAsync();

        var items = Items.ListByCandidate(ids[0]).ToDictionary(i => i.ChannelId);
        Assert.Equal(new HashSet<long> { farm, _channel }, items.Keys.ToHashSet());
        Assert.Equal(88, items[farm].Score);
        Assert.Equal([own], items[farm].InterestIds);
        Assert.Equal(55, items[_channel].Score);
        var candidate = Candidates.Get(ids[0])!;
        Assert.Equal(88, candidate.Score);
        Assert.Equal("Ein Satz.", candidate.Sentence);
        Assert.Equal([own, foreign], IdList.Parse(candidate.InterestIds));
    }

    [Fact]
    public async Task Ohne_Anriss_gibt_es_keinen_Satz()
    {
        _text = "";
        _toMerge.Add((CandidateOrigin.Auto, "Nur ein Titel"));
        _runner.RespondWith(r => ScoreAll(r, 70, _ => ",\"sentence\":\"Frei erfunden.\""));

        var (_, ids) = await RunAsync();

        Assert.Null(Candidates.Get(ids[0])!.Sentence);
        Assert.Equal(70, Candidates.Get(ids[0])!.Score);
    }

    [Fact]
    public async Task Zugeordnete_Quelle_wird_nur_fuer_ihren_Kanal_eingeordnet_und_nicht_noch_einmal()
    {
        var farm = Database.AddChannel("Hof");
        _source = new SourceRepository(Database).Add(new Source { Type = SourceType.Feed, Value = "https://a.example", Label = "A" });
        new SourceChannelRepository(Database).SetForSource(_source.Value, [_channel]);
        _path = FetchPath.Direct;
        _toMerge.Add((CandidateOrigin.Auto, "Thema"));
        _runner.RespondWith(r => ScoreAll(r, 70));

        var (_, ids) = await RunAsync();

        var prompt = Assert.Single(_runner.Requests).Prompt;
        Assert.DoesNotContain($"channel:{farm}", prompt);

        // Derselbe Kandidat in einem weiteren Lauf: kein zweiter Aufruf, solange kein neuer Kanal dazukommt.
        _toMerge.Clear();
        var again = ids[0];
        await RunWithAsync(again);
        Assert.Single(_runner.Requests);

        new SourceChannelRepository(Database).SetForSource(_source.Value, [_channel, farm]);
        await RunWithAsync(again);
        Assert.Equal(2, _runner.Requests.Count);
        Assert.Contains($"channel:{farm}", _runner.Requests[1].Prompt);
        Assert.DoesNotContain($"channel:{_channel}\"", _runner.Requests[1].Prompt);
        Assert.Equal([_channel, farm], Candidates.Get(again)!.ScoredChannelIds);
    }

    [Fact]
    public async Task Dublette_zu_einer_schon_eingeordneten_Meldung_geht_in_ihr_auf()
    {
        _toMerge.Add((CandidateOrigin.Auto, "Original"));
        _runner.RespondWith(r => ScoreAll(r, 70));
        var original = (await RunAsync()).Ids[0];
        _toMerge.Clear();
        _toMerge.Add((CandidateOrigin.Auto, "Dieselbe Nachricht woanders"));
        _runner.RespondWith(r => ScoreAll(r, 60, _ => $",\"duplicateOfId\":{original}"));

        var (_, ids) = await RunAsync();

        Assert.Contains($"- {original}: Original", _runner.Requests[^1].Prompt);
        Assert.Equal(original, Candidates.Get(ids[0])!.DuplicateOfCandidateId);
        Assert.Equal(2, Findings.ListByCandidate(original).Count);
        Assert.Equal(70, Candidates.Get(original)!.Score);
    }

    [Fact]
    public async Task Ueberblicks_Lauf_haelt_die_Tagesobergrenze_ein_und_der_Rest_bleibt_offen()
    {
        _settings.Save(new AppSettings { Overview = new OverviewSettings { MaxClassificationsPerDay = 3 } });
        _kind = RunKind.Overview;
        _toMerge.AddRange([(CandidateOrigin.Auto, "A"), (CandidateOrigin.Auto, "B")]);
        _runner.RespondWith(r => ScoreAll(r, 70));
        await RunAsync();
        _toMerge.Clear();
        _toMerge.AddRange([(CandidateOrigin.Auto, "C"), (CandidateOrigin.Auto, "D")]);

        var (result, ids) = await RunAsync();

        Assert.Equal([CandidateStatus.Scored, CandidateStatus.New], ids.Select(i => Candidates.Get(i)!.Status));
        using var output = JsonDocument.Parse(Checkpoints.Get(result.RunId!.Value, PipelineSteps.Prefilter)!.Output!);
        Assert.Equal(1, output.RootElement.GetProperty("waiting").GetInt32());
    }

    private async Task RunWithAsync(long candidateId)
    {
        var merge = new DummyStep(PipelineSteps.Merge, (_, _) => Task.FromResult(StepResult.Done($$"""{"candidates":[{{candidateId}}]}""")));
        var prefilter = new PrefilterStep(_settings, Database.Scopes(_settings, _time), Candidates, Findings, Items, new InterestRepository(Database),
            new RatingRepository(Database), new EpisodeTopicRepository(Database), _runner, new PromptLibrary(), _work, _time);
        await new RunOrchestrator([merge, prefilter], Runs, Checkpoints, new RunLock(Runs), new ProgressReporter(), time: _time)
            .StartAsync(new RunRequest { Trigger = RunTrigger.Manual, CollectSince = T0.AddDays(-7) }, Token).WaitAsync(TimeSpan.FromSeconds(10), Token);
    }
}
