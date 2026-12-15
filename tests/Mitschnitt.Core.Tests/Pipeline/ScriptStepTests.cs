using System.Text.Json;
using Microsoft.Extensions.Time.Testing;
using Mitschnitt.Core.Claude;
using Mitschnitt.Core.Pipeline;
using Mitschnitt.Core.Pipeline.Steps;
using Mitschnitt.Core.Prompts;
using Mitschnitt.Core.Settings;
using Mitschnitt.Core.Speech;
using Mitschnitt.Core.Storage.Repositories;
using Mitschnitt.Core.Tests.Fakes;
using Mitschnitt.Core.Tests.Storage;

namespace Mitschnitt.Core.Tests.Pipeline;

public sealed class ScriptStepTests : TempDatabase
{
    private const string Good =
        """{"title":"Skills","hook":"Was kann ein Ordner?","dialogue":[{"speaker":"B","text":"[curious] Was kann ein Ordner?"},{"speaker":"A","text":"Ein Skill bündelt Anweisungen."}],"closing":[{"text":"Für dein Projekt X passt das."}]}""";

    private readonly FakeTimeProvider _time = new(T0);
    private readonly SettingsStore _settings = new(Path.Combine(Path.GetTempPath(), "mitschnitt-tests", Guid.NewGuid().ToString("N"), "settings.json"));
    private readonly string _work = Path.Combine(Path.GetTempPath(), "mitschnitt-tests", Guid.NewGuid().ToString("N"), "script");

    private Action<long>? _moreTopics;

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private RunRepository Runs => new(Database);

    private EpisodeRepository Episodes => new(Database);

    private EpisodeTopicRepository EpisodeTopics => new(Database);

    private async Task<(RunStartResult Result, long EpisodeId)> RunAsync(IClaudeRunner runner, string? suggestion, int chars = 6000)
    {
        long episodeId = 0;
        var select = new DummyStep(PipelineSteps.Select, (context, _) =>
        {
            episodeId = Episodes.Add(new Episode { RunId = context.RunId, Kind = EpisodeKind.Short, Title = "", Hook = "", Script = "{}", CreatedAt = T0 });
            EpisodeTopics.Add(new EpisodeTopic
            {
                EpisodeId = episodeId, Position = 0, IsMain = true, Title = "Skills", Summary = "Worum es geht.",
                Facts = """[{"text":"Aussage","sourceUrl":"https://example.com"}]""", Suggestion = suggestion,
                Background = """[{"question":"Wie funktioniert ein Skill?","answer":"Eine Anleitung, die das Modell bei Bedarf lädt.","sourceUrl":"https://docs.example.com/skills"}]""",
            });
            _moreTopics?.Invoke(episodeId);
            return Task.FromResult(StepResult.Done(JsonSerializer.Serialize(new { episodeId, kind = "SHORT", chars, topics = Array.Empty<long>() })));
        });
        var script = new ScriptStep(_settings, Episodes, EpisodeTopics, runner, new PromptLibrary(), _work);
        var orchestrator = new RunOrchestrator([select, script], Runs, new RunCheckpointStore(new RunStepRepository(Database), _time),
            new RunLock(Runs), new ProgressReporter(), time: _time);
        var result = await orchestrator.StartAsync(new RunRequest { Trigger = RunTrigger.Manual, CollectSince = T0.AddDays(-7) }, Token)
            .WaitAsync(TimeSpan.FromSeconds(10), Token);
        return (result, episodeId);
    }

    [Fact]
    public async Task WritesScriptWithClosingBlockForSuggestions()
    {
        var runner = new FakeClaudeRunner().Enqueue(FakeClaudeRunner.Ok(Good));

        var (result, episodeId) = await RunAsync(runner, """{"projectName":"X","idea":"Skill bauen"}""");

        Assert.Equal(RunStatus.Succeeded, result.FinalStatus);
        var request = Assert.Single(runner.Requests);
        Assert.Equal("opus", request.Model);
        Assert.Equal(ClaudeTools.None, request.Tools);
        Assert.Contains("6000 Zeichen", request.Prompt, StringComparison.Ordinal);
        Assert.Contains("Skill bauen", request.Prompt, StringComparison.Ordinal);
        Assert.Contains("Wie funktioniert ein Skill?", request.Prompt, StringComparison.Ordinal);
        Assert.Contains("https://docs.example.com/skills", request.Prompt, StringComparison.Ordinal);
        Assert.Contains("Die Meldung selbst sagt dazu nichts", request.Prompt, StringComparison.Ordinal);
        Assert.DoesNotContain("A antwortet nur mit dem, was in den Themen steht", request.Prompt, StringComparison.Ordinal);
        var episode = Episodes.Get(episodeId)!;
        Assert.Equal("Skills", episode.Title);
        Assert.Equal("Was kann ein Ordner?", episode.Hook);
        Assert.Contains("Die Links findest du in der App.", episode.Script, StringComparison.Ordinal);
        Assert.Contains("\"closing\"", episode.Script, StringComparison.Ordinal);
    }

    [Fact]
    public async Task GroupsTopicsIntoBlocksPerChannelWithBriefs()
    {
        _moreTopics = episodeId =>
        {
            foreach (var (position, channel, depth) in new[] { (1, "Hof", TopicDepth.Deep), (2, "Hof", TopicDepth.Brief), (3, "Garten", TopicDepth.Brief) })
            {
                EpisodeTopics.Add(new EpisodeTopic
                {
                    EpisodeId = episodeId, Position = position, Title = $"T{position}", Summary = $"Satz {position}.", Facts = "[]", ChannelName = channel, Depth = depth,
                });
            }
        };
        var runner = new FakeClaudeRunner().Enqueue(FakeClaudeRunner.Ok(Good));

        await RunAsync(runner, suggestion: null);

        var prompt = runner.Requests[0].Prompt;
        var blocks = System.Text.RegularExpressions.Regex.Matches(prompt, "\"block\": (\\d),\\s+\"channel\": (null|\"\\w+\"),\\s+\"type\": \"(\\w+)\"")
            .Select(m => $"{m.Groups[1].Value} {m.Groups[2].Value} {m.Groups[3].Value}");
        Assert.Equal(["1 null VERTIEFT", "2 \"Hof\" VERTIEFT", "2 \"Hof\" KURZMELDUNG", "3 \"Garten\" KURZMELDUNG"], blocks);
        Assert.Contains("\"sentence\": \"Satz 2.\"", prompt, StringComparison.Ordinal);
        Assert.Equal(1, prompt.Split("\"main\": true").Length - 1);
    }

    [Fact]
    public async Task DropsClosingBlockWithoutSuggestions()
    {
        var runner = new FakeClaudeRunner().Enqueue(FakeClaudeRunner.Ok(Good));

        var (_, episodeId) = await RunAsync(runner, suggestion: null);

        Assert.DoesNotContain("closing", Episodes.Get(episodeId)!.Script, StringComparison.Ordinal);
        Assert.Contains("closing` bleibt leer", runner.Requests[0].Prompt, StringComparison.Ordinal);
    }

    [Fact]
    public async Task CorrectsOnceOnGreetingAndThenPostProcesses()
    {
        var greeting = Good.Replace("[curious] Was kann ein Ordner?", "Hallo und willkommen!", StringComparison.Ordinal);
        var runner = new FakeClaudeRunner().Enqueue(FakeClaudeRunner.Ok(greeting), FakeClaudeRunner.Ok(greeting));

        var (result, episodeId) = await RunAsync(runner, suggestion: null);

        Assert.Equal(RunStatus.Succeeded, result.FinalStatus);
        Assert.Equal(2, runner.Requests.Count);
        Assert.Contains("Begrüßung", runner.Requests[1].Prompt, StringComparison.Ordinal);
        Assert.DoesNotContain("Hallo", Episodes.Get(episodeId)!.Script, StringComparison.Ordinal);
    }

    [Fact]
    public void ReportsOverlength()
    {
        var draft = new ScriptDraft("T", "H", [new DialogueTurn(DialogueSpeaker.B, new string('x', 150))], ["y"]);
        Assert.Contains(ScriptStep.Problems(draft, 100), p => p.Contains("151 Zeichen", StringComparison.Ordinal));
        Assert.Empty(ScriptStep.Problems(draft, 200));
    }
}
