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

public sealed class SuggestStepTests : TempDatabase
{
    private const string Script =
        """{"title":"Skills","hook":"Was kann ein Ordner?","dialogue":[{"speaker":"B","text":"Was kann ein Ordner?"},{"speaker":"A","text":"Ein Skill bündelt Anweisungen."}],"closing":[{"text":"Für Mitschnitt lohnt ein Skill."}]}""";

    private readonly FakeTimeProvider _time = new(T0);
    private readonly SettingsStore _settings = new(Path.Combine(Path.GetTempPath(), "mitschnitt-tests", Guid.NewGuid().ToString("N"), "settings.json"));
    private readonly string _work = Path.Combine(Path.GetTempPath(), "mitschnitt-tests", Guid.NewGuid().ToString("N"), "suggest");

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private RunRepository Runs => new(Database);

    private EpisodeRepository Episodes => new(Database);

    private EpisodeTopicRepository EpisodeTopics => new(Database);

    private ProjectRepository Projects => new(Database);

    private long AddProject(BriefStatus status = BriefStatus.Ready, bool enabled = true) => Projects.Add(new Project
    {
        Name = "Mitschnitt", Path = Path.Combine(_work, Guid.NewGuid().ToString("N")), Enabled = enabled,
        Brief = """{"purpose":"Podcast-App","stack":["C#"]}""", BriefStatus = status,
    });

    private async Task<(RunStartResult Result, long EpisodeId)> RunAsync(IClaudeRunner runner, bool withScript = false)
    {
        long episodeId = 0;
        var select = new DummyStep(PipelineSteps.Select, (context, _) =>
        {
            episodeId = Episodes.Add(new Episode { RunId = context.RunId, Kind = EpisodeKind.Short, Title = "", Hook = "", Script = "{}", CreatedAt = T0 });
            foreach (var (title, position) in new[] { ("Skills", 0), ("Benchmark", 1) })
            {
                EpisodeTopics.Add(new EpisodeTopic
                {
                    EpisodeId = episodeId, Position = position, IsMain = position == 0, Title = title, Summary = "Worum es geht.",
                    Facts = """[{"text":"Aussage","sourceUrl":"https://example.com"}]""",
                });
            }

            EpisodeTopics.Add(new EpisodeTopic
            {
                EpisodeId = episodeId, Position = 2, Title = "Nur kurz", Summary = "Satz.", Facts = "[]", Depth = TopicDepth.Brief,
            });

            return Task.FromResult(StepResult.Done(JsonSerializer.Serialize(new { episodeId, kind = "SHORT", chars = 6000, topics = Array.Empty<long>() })));
        });
        IRunStep[] steps = withScript
            ? [select, Suggest(runner), new ScriptStep(_settings, Episodes, EpisodeTopics, runner, new PromptLibrary(), _work)]
            : [select, Suggest(runner)];
        var orchestrator = new RunOrchestrator(steps, Runs, new RunCheckpointStore(new RunStepRepository(Database), _time),
            new RunLock(Runs), new ProgressReporter(), time: _time);
        var result = await orchestrator.StartAsync(new RunRequest { Trigger = RunTrigger.Manual, CollectSince = T0.AddDays(-7) }, Token)
            .WaitAsync(TimeSpan.FromSeconds(10), Token);
        return (result, episodeId);
    }

    private SuggestStep Suggest(IClaudeRunner runner) => new(_settings, Projects, EpisodeTopics, runner, new PromptLibrary(), _work);

    private IReadOnlyList<EpisodeTopic> Topics(long episodeId) => [.. EpisodeTopics.ListByEpisode(episodeId).OrderBy(t => t.Position)];

    private static Func<ClaudeRequest, ClaudeOutcome> Respond(Func<long, long, string> items) => request =>
    {
        if (request.Step == ScriptStep.PromptName)
        {
            return FakeClaudeRunner.Ok(Script);
        }

        var ids = System.Text.RegularExpressions.Regex.Matches(request.Prompt, "\"topicId\": (\\d+)").Select(m => long.Parse(m.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture)).ToList();
        return FakeClaudeRunner.Ok(items(ids[0], ids[1]));
    };

    [Fact]
    public async Task NotFittingIsTheNormalCase()
    {
        AddProject();
        var runner = new FakeClaudeRunner().RespondWith(Respond((a, b) =>
            $$"""{"items":[{"topicId":{{a}},"fits":false},{"topicId":{{b}},"fits":false}]}"""));

        var (result, episodeId) = await RunAsync(runner);

        Assert.Equal(RunStatus.Succeeded, result.FinalStatus);
        var request = Assert.Single(runner.Requests);
        Assert.Equal("sonnet", request.Model);
        Assert.Equal(ClaudeTools.None, request.Tools);
        Assert.Contains("Podcast-App", request.Prompt, StringComparison.Ordinal);
        Assert.DoesNotContain("Nur kurz", request.Prompt, StringComparison.Ordinal);
        Assert.Contains("„Passt nicht“ ist der Normalfall", request.Prompt, StringComparison.Ordinal);
        Assert.All(Topics(episodeId), t => Assert.Null(t.Suggestion));
    }

    [Fact]
    public async Task StoresOnlyCompleteFittingSuggestions()
    {
        var projectId = AddProject();
        var runner = new FakeClaudeRunner().RespondWith(Respond((a, b) =>
            $$"""{"items":[{"topicId":{{a}},"fits":true,"projectId":{{projectId}},"area":"Pipeline","idea":"Skill bauen","benefit":"Weniger Prompt-Code"},{"topicId":{{b}},"fits":true,"projectId":{{projectId}},"area":"","idea":"x","benefit":"y"}]}"""));

        var (_, episodeId) = await RunAsync(runner);

        var topics = Topics(episodeId);
        var suggestion = JsonDocument.Parse(topics[0].Suggestion!).RootElement;
        Assert.Equal(projectId, suggestion.GetProperty("projectId").GetInt64());
        Assert.Equal("Mitschnitt", suggestion.GetProperty("projectName").GetString());
        Assert.Equal("Pipeline", suggestion.GetProperty("area").GetString());
        Assert.Equal("Skill bauen", suggestion.GetProperty("idea").GetString());
        Assert.Equal("Weniger Prompt-Code", suggestion.GetProperty("benefit").GetString());
        Assert.Null(topics[1].Suggestion);
    }

    [Fact]
    public async Task IgnoresUnknownProject()
    {
        AddProject();
        var runner = new FakeClaudeRunner().RespondWith(Respond((a, _) =>
            $$"""{"items":[{"topicId":{{a}},"fits":true,"projectId":999,"area":"A","idea":"I","benefit":"B"}]}"""));

        var (_, episodeId) = await RunAsync(runner);

        Assert.All(Topics(episodeId), t => Assert.Null(t.Suggestion));
    }

    [Fact]
    public async Task SkipsWithoutReadyBriefs()
    {
        AddProject(BriefStatus.Pending);
        AddProject(enabled: false);
        var runner = new FakeClaudeRunner();

        var (result, _) = await RunAsync(runner);

        Assert.Equal(RunStatus.Succeeded, result.FinalStatus);
        Assert.Empty(runner.Requests);
        Assert.Equal(RunStepStatus.Skipped, new RunStepRepository(Database).Get(result.RunId!.Value, PipelineSteps.Suggest)!.Status);
    }

    [Fact]
    public async Task FailedCallLeavesNoteAndNoSuggestions()
    {
        AddProject();
        var runner = new FakeClaudeRunner().Enqueue(FakeClaudeRunner.Failure(ClaudeOutcomeKind.SchemaError));

        var (result, episodeId) = await RunAsync(runner);

        Assert.Equal(RunStatus.Partial, result.FinalStatus);
        Assert.All(Topics(episodeId), t => Assert.Null(t.Suggestion));
    }

    [Fact]
    public async Task SuggestionsReachTheClosingBlockOfTheScript()
    {
        var projectId = AddProject();
        var runner = new FakeClaudeRunner().RespondWith(Respond((a, _) =>
            $$"""{"items":[{"topicId":{{a}},"fits":true,"projectId":{{projectId}},"area":"Pipeline","idea":"Skill bauen","benefit":"Weniger Prompt-Code"}]}"""));

        var (result, episodeId) = await RunAsync(runner, withScript: true);

        Assert.Equal(RunStatus.Succeeded, result.FinalStatus);
        var scriptRequest = runner.Requests.Single(r => r.Step == ScriptStep.PromptName);
        Assert.Contains("Skill bauen", scriptRequest.Prompt, StringComparison.Ordinal);
        Assert.Contains("vorschlag:1", scriptRequest.Prompt, StringComparison.Ordinal);
        Assert.Contains("\"closing\"", Episodes.Get(episodeId)!.Script, StringComparison.Ordinal);
    }
}
