using Mitschnitt.Core.Pipeline;
using Mitschnitt.Core.Storage.Repositories;
using Mitschnitt.Core.Tests.Storage;

namespace Mitschnitt.Core.Tests.Pipeline;

public sealed class RunDetailsTests : TempDatabase
{
    [Fact]
    public void Lauf_mit_Schritten_Hinweisen_Verbrauch_je_Schritt_und_Folge()
    {
        var runs = new RunRepository(Database);
        var steps = new RunStepRepository(Database);
        var calls = new ClaudeCallRepository(Database);
        var runId = runs.Add(new Run { Trigger = RunTrigger.CatchUp, CollectSince = T0, StartedAt = T0 });
        runs.SetNotes(runId, "[\"Quelle X ausgefallen\"]");
        runs.SetStatus(runId, RunStatus.Partial, T0.AddMinutes(9));
        var precheck = steps.Start(runId, PipelineSteps.Precheck, "", T0);
        steps.Finish(precheck, RunStepStatus.Done, null, null, T0.AddSeconds(5));
        var analyze = steps.Start(runId, PipelineSteps.Analyze, "topic:1", T0.AddMinutes(1));
        steps.Finish(analyze, RunStepStatus.Failed, null, "keine Belege", T0.AddMinutes(2));
        calls.Add(Call(runId, PipelineSteps.Analyze, 100, 0.5));
        calls.Add(Call(runId, PipelineSteps.Analyze, 50, null));
        calls.Add(Call(runId, PipelineSteps.Prefilter, 10, null));
        var episodeId = new EpisodeRepository(Database).Add(new Episode
        {
            RunId = runId, Kind = EpisodeKind.Short, Title = "t", Hook = "h", Script = "{}", CreatedAt = T0,
        });

        var detail = new RunDetails(runs, steps, calls, new EpisodeRepository(Database)).Get(runId)!;

        Assert.Equal("CATCH_UP", detail.Trigger);
        Assert.Equal("PARTIAL", detail.Status);
        Assert.Equal(T0.AddMinutes(9), detail.FinishedAt);
        Assert.Equal(["Quelle X ausgefallen"], detail.Notes);
        Assert.Equal([PipelineSteps.Precheck, PipelineSteps.Analyze], detail.Steps.Select(s => s.Step));
        Assert.Equal("FAILED", detail.Steps[1].Status);
        Assert.Equal("topic:1", detail.Steps[1].ItemKey);
        Assert.Equal("keine Belege", detail.Steps[1].Error);
        Assert.Equal([PipelineSteps.Prefilter, PipelineSteps.Analyze], detail.Usage.Select(u => u.Step));
        var usage = detail.Usage[1];
        Assert.Equal(2, usage.Calls);
        Assert.Equal(150, usage.InputTokens);
        Assert.Equal(2, usage.WebSearches);
        Assert.Equal(0.5, usage.ReportedCostUsd);
        Assert.Null(detail.Usage[0].ReportedCostUsd);
        Assert.Equal(episodeId, detail.EpisodeId);
    }

    [Fact]
    public void Quellen_Elemente_tragen_ihre_Quelle_mit()
    {
        var runs = new RunRepository(Database);
        var steps = new RunStepRepository(Database);
        var sources = new SourceRepository(Database);
        var feedId = sources.Add(new Source { Type = SourceType.Feed, Value = "https://example.com/feed", Label = "Beispiel" });
        var runId = runs.Add(new Run { Trigger = RunTrigger.Manual, CollectSince = T0, StartedAt = T0 });
        steps.Start(runId, PipelineSteps.CollectDirect, "", T0);
        steps.Start(runId, PipelineSteps.CollectDirect, $"source:{feedId}", T0);
        steps.Start(runId, PipelineSteps.CollectDirect, "source:999999", T0);
        steps.Start(runId, PipelineSteps.Analyze, "topic:1", T0);

        var detail = new RunDetails(runs, steps, new ClaudeCallRepository(Database), new EpisodeRepository(Database), sources).Get(runId)!;

        var bySource = detail.Steps.ToDictionary(s => s.ItemKey, s => s.Source);
        Assert.Equal(new RunStepSource { Id = feedId, Type = "FEED", Value = "https://example.com/feed", Label = "Beispiel" }, bySource[$"source:{feedId}"]);
        Assert.Null(bySource[""]);
        Assert.Null(bySource["source:999999"]);
        Assert.Null(bySource["topic:1"]);
    }

    [Theory]
    [InlineData("source:12", 12L)]
    [InlineData("source:", null)]
    [InlineData("source:-1", null)]
    [InlineData("topic:12", null)]
    [InlineData("", null)]
    public void Elementschluessel_einer_Quelle_wird_erkannt(string key, long? expected)
    {
        Assert.Equal(expected, Mitschnitt.Core.Pipeline.Steps.SourceItems.ParseKey(key));
    }

    [Fact]
    public void Unbekannter_Lauf_ist_null()
    {
        Assert.Null(new RunDetails(new RunRepository(Database), new RunStepRepository(Database), new ClaudeCallRepository(Database),
            new EpisodeRepository(Database)).Get(42));
    }

    private static ClaudeCallRecord Call(long runId, string step, long inputTokens, double? cost) => new()
    {
        RunId = runId, Step = step, Model = "opus", InputTokens = inputTokens, WebSearches = 1, ReportedCostUsd = cost, DurationMs = 1000,
        Outcome = ClaudeCallOutcome.Ok, At = T0,
    };

    [Fact]
    public void Vertonte_Abschnitte_zeigen_Zeichen_Dauer_und_Stimme()
    {
        var runs = new RunRepository(Database);
        var steps = new RunStepRepository(Database);
        var runId = runs.Add(new Run { Trigger = RunTrigger.Manual, CollectSince = T0, StartedAt = T0 });
        var normal = steps.Start(runId, PipelineSteps.Speech, "chunk:1", T0);
        steps.Finish(normal, RunStepStatus.Done, """{"file":"chunk-1.mp3","voice":"ELEVENLABS","credits":700,"hash":"ab","chars":1843,"seconds":125.4}""", null, T0);
        var odd = steps.Start(runId, PipelineSteps.Speech, "chunk:2", T0);
        steps.Finish(odd, RunStepStatus.Done, """{"file":"chunk-2.mp3","voice":"WINDOWS","chars":1000,"seconds":200}""", null, T0);
        var old = steps.Start(runId, PipelineSteps.Speech, "chunk:3", T0);
        steps.Finish(old, RunStepStatus.Done, """{"file":"chunk-3.mp3","voice":"ELEVENLABS","credits":1}""", null, T0);

        var detail = new RunDetails(runs, steps, new ClaudeCallRepository(Database), new EpisodeRepository(Database)).Get(runId)!;

        Assert.Equal("1.843 Zeichen · 2:05 · ElevenLabs", detail.Steps[0].Detail);
        Assert.Equal("1.000 Zeichen · 3:20 · Windows-Stimme · auffällig lang", detail.Steps[1].Detail);
        Assert.Null(detail.Steps[2].Detail);
    }
}
