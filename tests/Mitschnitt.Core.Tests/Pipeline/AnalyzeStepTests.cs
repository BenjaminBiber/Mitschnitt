using System.Text.Json;
using Microsoft.Extensions.Time.Testing;
using Mitschnitt.Core.Channels;
using Mitschnitt.Core.Claude;
using Mitschnitt.Core.Pipeline;
using Mitschnitt.Core.Pipeline.Steps;
using Mitschnitt.Core.Prompts;
using Mitschnitt.Core.Settings;
using Mitschnitt.Core.Storage.Repositories;
using Mitschnitt.Core.Tests.Fakes;
using Mitschnitt.Core.Tests.Storage;

namespace Mitschnitt.Core.Tests.Pipeline;

public sealed class AnalyzeStepTests : TempDatabase
{
    private const string Usable =
        """{"usable":true,"summary":"Worum es geht.","facts":[{"text":"Aussage","sourceUrl":"https://example.com/beleg"}],"openQuestions":["Offen?"],"links":[{"type":"REPO","url":"https://github.com/a/b","label":"Repo"}]}""";

    private readonly FakeTimeProvider _time = new(T0);
    private readonly SettingsStore _settings = new(Path.Combine(Path.GetTempPath(), "mitschnitt-tests", Guid.NewGuid().ToString("N"), "settings.json"));
    private readonly string _work = Path.Combine(Path.GetTempPath(), "mitschnitt-tests", Guid.NewGuid().ToString("N"), "analyze");
    private readonly FakePreviewImageResolver _images = new(new Uri("https://example.com/og.png"));
    private readonly List<CandidateOrigin> _topics = [];
    private long? _topicChannel;
    private bool _withBrief;

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private RunRepository Runs => new(Database);

    private CandidateRepository Candidates => new(Database);

    private FindingRepository Findings => new(Database);

    private EpisodeTopicRepository EpisodeTopics => new(Database);

    private TipRepository Tips => new(Database);

    private SourceBlockRepository Blocks => new(Database);

    private void Block(SourceBlockKind kind, string value) => Blocks.Add(new SourceBlock { Kind = kind, Value = value, CreatedAt = T0 });

    private RunCheckpointStore Checkpoints => new(new RunStepRepository(Database), _time);

    private async Task<(RunStartResult Result, List<long> Ids, long EpisodeId)> RunAsync(IClaudeRunner runner)
    {
        var ids = new List<long>();
        long episodeId = 0;
        var select = new DummyStep(PipelineSteps.Select, (context, _) =>
        {
            episodeId = new EpisodeRepository(Database).Add(new Episode
            {
                RunId = context.RunId, Kind = EpisodeKind.Full, Title = "", Hook = "", Script = "{}", CreatedAt = T0,
            });
            foreach (var origin in _topics)
            {
                var id = Candidates.Add(new Candidate { TopicKey = $"key:{Guid.NewGuid():N}", RunId = context.RunId, Kind = CandidateKind.Tool, Origin = origin });
                Candidates.SetStatus(id, CandidateStatus.Selected);
                var externalId = origin == CandidateOrigin.Tip
                    ? MergeStep.TipExternalId(Tips.Add(new Tip { Url = $"https://example.com/{id}", CreatedAt = T0 }))
                    : $"ext:{id}";
                var findingId = Findings.AddIfNew(new Finding
                {
                    ExternalId = externalId, Url = $"https://example.com/{id}", Title = $"Thema {id}", Text = "Text",
                    FetchPath = FetchPath.Tip, FirstSeenAt = T0,
                })!.Value;
                Findings.AssignCandidate(findingId, id);
                EpisodeTopics.Add(new EpisodeTopic
                {
                    EpisodeId = episodeId, CandidateId = id, Position = ids.Count, IsMain = ids.Count == 0, IsTip = origin == CandidateOrigin.Tip,
                    Title = $"Thema {id}", Summary = "", Facts = "[]", ChannelId = _topicChannel,
                });
                ids.Add(id);
            }

            if (_withBrief)
            {
                var id = Candidates.Add(new Candidate { TopicKey = "kurz", RunId = context.RunId, Kind = CandidateKind.Tool, Origin = CandidateOrigin.Auto });
                EpisodeTopics.Add(new EpisodeTopic
                {
                    EpisodeId = episodeId, CandidateId = id, Position = 99, Title = "Kurz", Summary = "Satz.", Facts = "[]", Depth = TopicDepth.Brief,
                });
            }

            return Task.FromResult(StepResult.Done(JsonSerializer.Serialize(new { episodeId, kind = "FULL", chars = 6200, topics = ids })));
        });
        var analyze = new AnalyzeStep(_settings, Candidates, Findings, EpisodeTopics, Tips, runner, new PromptLibrary(), _images, _work, blocks: Blocks,
            profiles: new ChannelProfile(new ChannelRepository(Database), new InterestRepository(Database)));
        var orchestrator = new RunOrchestrator([select, analyze], Runs, Checkpoints, new RunLock(Runs), new ProgressReporter(), time: _time);
        var result = await orchestrator.StartAsync(new RunRequest { Trigger = RunTrigger.Manual, CollectSince = T0.AddDays(-7) }, Token)
            .WaitAsync(TimeSpan.FromSeconds(10), Token);
        return (result, ids, episodeId);
    }

    [Fact]
    public async Task AnalyzesOnlyDeepTopicsWithTheProfileOfTheirChannel()
    {
        _topicChannel = Database.AddChannel("Hof", perspective: "Kleiner Betrieb.");
        Database.AddChannel("KI", perspective: "Entwickler.");
        _topics.Add(CandidateOrigin.Auto);
        _withBrief = true;
        var runner = new FakeClaudeRunner().RespondWith(_ => FakeClaudeRunner.Ok(Usable));

        var (_, _, episodeId) = await RunAsync(runner);

        var request = Assert.Single(runner.Requests);
        Assert.Contains("Kleiner Betrieb.", request.Prompt, StringComparison.Ordinal);
        Assert.DoesNotContain("Entwickler.", request.Prompt, StringComparison.Ordinal);
        Assert.Equal(["Worum es geht.", "Satz."], EpisodeTopics.ListByEpisode(episodeId).Select(t => t.Summary));
    }

    [Fact]
    public async Task BriefsCarryTheEpisodeWhenAllDeepTopicsAreDropped()
    {
        _topics.Add(CandidateOrigin.Auto);
        _withBrief = true;

        var (result, _, episodeId) = await RunAsync(new FakeClaudeRunner().RespondWith(_ => FakeClaudeRunner.Ok("""{"usable":false,"summary":"","facts":[],"openQuestions":[],"links":[]}""")));

        Assert.NotEqual(RunStatus.Nothing, result.FinalStatus);
        Assert.Equal("Kurz", Assert.Single(EpisodeTopics.ListByEpisode(episodeId)).Title);
    }

    [Fact]
    public async Task AnalyzesThreeTopicsInParallelWithCheckpointPerTopic()
    {
        for (var i = 0; i < 5; i++)
        {
            _topics.Add(CandidateOrigin.Auto);
        }

        var runner = new ConcurrencyClaudeRunner(AnalyzeStep.Parallelism, _ => FakeClaudeRunner.Ok(Usable));

        var (result, ids, episodeId) = await RunAsync(runner);

        Assert.Equal(RunStatus.Succeeded, result.FinalStatus);
        Assert.Equal(AnalyzeStep.Parallelism, runner.MaxConcurrent);
        Assert.Equal(5, runner.Requests.Count);
        Assert.All(runner.Requests, r =>
        {
            Assert.Equal(ClaudeTools.Web, r.Tools);
            Assert.Equal("sonnet", r.Model);
            Assert.Equal(AnalyzeStep.PromptName, r.Step);
            Assert.Contains($"höchstens {AnalyzeStep.MaxSourceWebCalls} Web-Aufrufe", r.Prompt, StringComparison.Ordinal);
        });
        Assert.Single(runner.Requests, r => r.Prompt.Contains($"höchstens {AnalyzeStep.MaxBackgroundWebCallsMain} weitere", StringComparison.Ordinal));
        Assert.Equal(4, runner.Requests.Count(r => r.Prompt.Contains($"höchstens {AnalyzeStep.MaxBackgroundWebCalls} weitere", StringComparison.Ordinal)));
        foreach (var id in ids)
        {
            Assert.Equal(RunStepStatus.Done, Checkpoints.Get(result.RunId!.Value, PipelineSteps.Analyze, AnalyzeStep.ItemKey(id))!.Status);
        }

        var topic = EpisodeTopics.ListByEpisode(episodeId)[0];
        Assert.Equal("Worum es geht.", topic.Summary);
        Assert.Contains("https://example.com/beleg", topic.Facts, StringComparison.Ordinal);
        Assert.Contains("REPO", topic.Links, StringComparison.Ordinal);
        Assert.Contains("Offen?", topic.OpenQuestions, StringComparison.Ordinal);
        Assert.Equal("[]", topic.Background);
        Assert.Contains($"https://example.com/{ids[0]}", topic.SourceUrls, StringComparison.Ordinal);
        Assert.Equal("https://example.com/og.png", topic.ImageUrl);
    }

    [Fact]
    public async Task StoresBackgroundWithSourceSeparatelyFromFindings()
    {
        _topics.Add(CandidateOrigin.Auto);
        const string background =
            """
            "background":[
              {"question":"Wie funktioniert das?","answer":"Grundsätzlich so.","sourceUrl":"https://wiki.example.org/x"},
              {"question":"Ohne Beleg?","answer":"Behauptung","sourceUrl":"keine-url"},
              {"question":"","answer":"Leer","sourceUrl":"https://wiki.example.org/leer"},
              {"question":"2","answer":"b","sourceUrl":"https://h.example/2"},
              {"question":"3","answer":"c","sourceUrl":"https://h.example/3"},
              {"question":"4","answer":"d","sourceUrl":"https://h.example/4"},
              {"question":"5","answer":"e","sourceUrl":"https://h.example/5"}
            ],
            """;
        var runner = new FakeClaudeRunner().RespondWith(_ => FakeClaudeRunner.Ok(Usable.Replace("\"openQuestions\"", background + "\"openQuestions\"", StringComparison.Ordinal)));

        var (result, _, episodeId) = await RunAsync(runner);

        Assert.Equal(RunStatus.Succeeded, result.FinalStatus);
        var topic = EpisodeTopics.ListByEpisode(episodeId)[0];
        var items = JsonSerializer.Deserialize<JsonElement>(topic.Background).EnumerateArray().ToList();
        Assert.Equal(AnalyzeStep.MaxBackgroundItems, items.Count);
        Assert.Equal("Wie funktioniert das?", items[0].GetProperty("question").GetString());
        Assert.Equal("Grundsätzlich so.", items[0].GetProperty("answer").GetString());
        Assert.Equal("https://wiki.example.org/x", items[0].GetProperty("sourceUrl").GetString());
        Assert.DoesNotContain("keine-url", topic.Background, StringComparison.Ordinal);
        Assert.DoesNotContain("https://h.example/5", topic.Background, StringComparison.Ordinal);
        Assert.DoesNotContain("wiki.example.org", topic.SourceUrls, StringComparison.Ordinal);
    }

    [Fact]
    public async Task KeepsDeliveredImageWithoutResolver()
    {
        _topics.Add(CandidateOrigin.Auto);
        var runner = new FakeClaudeRunner().RespondWith(_ => FakeClaudeRunner.Ok(Usable.Replace("\"links\"", "\"imageUrl\":\"https://cdn.example.com/bild.jpg\",\"links\"", StringComparison.Ordinal)));

        var (_, _, episodeId) = await RunAsync(runner);

        Assert.Equal("https://cdn.example.com/bild.jpg", EpisodeTopics.ListByEpisode(episodeId)[0].ImageUrl);
        Assert.Empty(_images.Requests);
    }

    [Theory]
    [InlineData("""{"usable":false,"summary":"Nichts","facts":[],"openQuestions":[],"links":[]}""")]
    [InlineData("""{"usable":true,"summary":"x","facts":[{"text":"Aussage","sourceUrl":"keine-url"}],"openQuestions":[],"links":[]}""")]
    public async Task DropsTopicWithoutEvidence(string answer)
    {
        _topics.Add(CandidateOrigin.Auto);
        _topics.Add(CandidateOrigin.Auto);
        var runner = new FakeClaudeRunner().RespondWith(r => FakeClaudeRunner.Ok(r.ItemKey.EndsWith(":1", StringComparison.Ordinal) ? answer : Usable));

        var (result, ids, episodeId) = await RunAsync(runner);

        Assert.Equal(RunStatus.Partial, result.FinalStatus);
        Assert.Equal(CandidateStatus.Dropped, Candidates.Get(ids[0])!.Status);
        Assert.Equal([ids[1]], EpisodeTopics.ListByEpisode(episodeId).Select(t => t.CandidateId!.Value));
        Assert.Contains("verworfen", Runs.Get(result.RunId!.Value)!.Notes, StringComparison.Ordinal);
    }

    [Fact]
    public async Task RejectsTipWithReasonWhenNoTopicRemains()
    {
        _topics.Add(CandidateOrigin.Tip);
        var runner = new FakeClaudeRunner().RespondWith(_ => FakeClaudeRunner.Ok("""{"usable":false,"summary":"","facts":[],"openQuestions":[],"links":[]}"""));

        var (result, ids, _) = await RunAsync(runner);

        var candidate = Candidates.Get(ids[0])!;
        Assert.Equal(CandidateStatus.Rejected, candidate.Status);
        var tip = Assert.Single(Tips.List());
        Assert.Equal(TipStatus.Rejected, tip.Status);
        Assert.False(string.IsNullOrWhiteSpace(tip.Reason));
        using var output = JsonDocument.Parse(Checkpoints.Get(result.RunId!.Value, PipelineSteps.Analyze)!.Output!);
        Assert.Equal(0, output.RootElement.GetProperty("analyzed").GetInt32());
        Assert.Equal(1, output.RootElement.GetProperty("dropped").GetInt32());
    }

    [Fact]
    public async Task DropsTopicWhenCallFails()
    {
        _topics.Add(CandidateOrigin.Auto);
        _topics.Add(CandidateOrigin.Auto);
        var runner = new FakeClaudeRunner().RespondWith(r => r.ItemKey == AnalyzeStep.ItemKey(1)
            ? FakeClaudeRunner.Failure(ClaudeOutcomeKind.Timeout)
            : FakeClaudeRunner.Ok(Usable));

        var (_, ids, episodeId) = await RunAsync(runner);

        Assert.Equal(CandidateStatus.Dropped, Candidates.Get(ids[0])!.Status);
        Assert.Single(EpisodeTopics.ListByEpisode(episodeId));
    }

    [Fact]
    public async Task Sperrliste_geht_in_Prompt_und_Abrufverbot_und_sortiert_Belege_Hintergrund_Links_und_Bild_aus()
    {
        _topics.Add(CandidateOrigin.Auto);
        Block(SourceBlockKind.Domain, "gesperrt.de");
        Block(SourceBlockKind.GithubOwner, "spam");
        const string answer = """
            {"usable":true,"summary":"S","facts":[
              {"text":"Gut","sourceUrl":"https://example.com/beleg"},
              {"text":"Schlecht","sourceUrl":"https://www.gesperrt.de/a"}],
             "background":[
              {"question":"Wie geht das?","answer":"So.","sourceUrl":"https://wiki.example.org/x"},
              {"question":"Und dort?","answer":"Anders.","sourceUrl":"https://wissen.gesperrt.de/y"}],
             "openQuestions":[],
             "links":[{"type":"REPO","url":"https://github.com/spam/tool","label":"Repo"},{"type":"DOCS","url":"https://docs.example.com/","label":"Docs"}],
             "imageUrl":"https://cdn.gesperrt.de/bild.png"}
            """;
        var runner = new FakeClaudeRunner().RespondWith(_ => FakeClaudeRunner.Ok(answer));

        var (result, _, episodeId) = await RunAsync(runner);

        var request = Assert.Single(runner.Requests);
        Assert.Equal(["gesperrt.de"], request.DeniedDomains);
        Assert.Contains("gesperrt.de, github.com/spam", request.Prompt, StringComparison.Ordinal);
        var topic = Assert.Single(EpisodeTopics.ListByEpisode(episodeId));
        Assert.Contains("example.com/beleg", topic.Facts, StringComparison.Ordinal);
        Assert.DoesNotContain("gesperrt.de", topic.Facts, StringComparison.Ordinal);
        Assert.DoesNotContain("github.com/spam", topic.Links, StringComparison.Ordinal);
        Assert.DoesNotContain("gesperrt.de", topic.SourceUrls, StringComparison.Ordinal);
        Assert.Contains("wiki.example.org/x", topic.Background, StringComparison.Ordinal);
        Assert.DoesNotContain("gesperrt.de", topic.Background, StringComparison.Ordinal);
        Assert.Equal("https://example.com/og.png", topic.ImageUrl);
        Assert.Contains(AnalyzeStep.BlockedNote(topic.Title, 4), RunNotes.Read(Runs.Get(result.RunId!.Value)!.Notes));
    }

    [Fact]
    public async Task Thema_nur_mit_gesperrten_Belegen_wird_verworfen()
    {
        _topics.Add(CandidateOrigin.Auto);
        _topics.Add(CandidateOrigin.Auto);
        Block(SourceBlockKind.Domain, "gesperrt.de");
        var runner = new FakeClaudeRunner().RespondWith(r => FakeClaudeRunner.Ok(r.ItemKey.EndsWith(":1", StringComparison.Ordinal)
            ? Usable.Replace("https://example.com/beleg", "https://gesperrt.de/beleg", StringComparison.Ordinal)
            : Usable));

        var (result, ids, episodeId) = await RunAsync(runner);

        Assert.Equal(RunStatus.Partial, result.FinalStatus);
        Assert.Equal(CandidateStatus.Dropped, Candidates.Get(ids[0])!.Status);
        Assert.Equal(AnalyzeStep.AllEvidenceBlocked, Candidates.Get(ids[0])!.RejectReason);
        Assert.Equal([ids[1]], EpisodeTopics.ListByEpisode(episodeId).Select(t => t.CandidateId!.Value));
    }

    [Fact]
    public async Task Ohne_Sperren_steht_keine_im_Prompt()
    {
        _topics.Add(CandidateOrigin.Auto);
        var runner = new FakeClaudeRunner().RespondWith(_ => FakeClaudeRunner.Ok(Usable));

        await RunAsync(runner);

        var request = Assert.Single(runner.Requests);
        Assert.Empty(request.DeniedDomains);
        Assert.Contains("Gesperrte Quellen (einschließlich Unterdomains): (keine).", request.Prompt, StringComparison.Ordinal);
    }
}
