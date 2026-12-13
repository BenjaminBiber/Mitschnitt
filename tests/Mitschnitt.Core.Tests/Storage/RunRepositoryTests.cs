using Microsoft.Data.Sqlite;
using Mitschnitt.Core.Storage.Repositories;

namespace Mitschnitt.Core.Tests.Storage;

public sealed class RunRepositoryTests : TempDatabase
{
    [Fact]
    public void Laeufe_mit_hoechstens_einem_aktiven()
    {
        var repository = new RunRepository(Database);
        var first = repository.Add(new Run
        {
            Trigger = RunTrigger.CatchUp, ScheduledFor = T0.AddHours(-1), CollectSince = T0.AddDays(-3), StartedAt = T0,
        });

        var run = repository.GetActive()!;
        Assert.Equal(first, run.Id);
        Assert.Equal(RunTrigger.CatchUp, run.Trigger);
        Assert.Equal(RunStatus.Running, run.Status);
        Assert.Equal(T0.AddHours(-1), run.ScheduledFor);
        Assert.Equal("[]", run.Notes);
        Assert.Throws<SqliteException>(() => repository.Add(new Run { Trigger = RunTrigger.Manual, CollectSince = T0, StartedAt = T0 }));

        Assert.True(repository.SetStatus(first, RunStatus.Paused));
        Assert.Equal(RunStatus.Paused, repository.GetActive()!.Status);
        Assert.True(repository.SetClaudeInfo(first, "2.1.0", "standard"));
        Assert.True(repository.SetNotes(first, "[\"Reddit ausgefallen\"]"));
        Assert.True(repository.SetStatus(first, RunStatus.Partial, T0.AddMinutes(30)));
        Assert.Null(repository.GetActive());

        var second = repository.Add(new Run { Trigger = RunTrigger.Manual, CollectSince = T0, StartedAt = T0.AddDays(1) });
        Assert.Equal(second, repository.GetLatest()!.Id);
        Assert.Equal([second, first], repository.ListRecent(5).Select(r => r.Id));

        var finished = repository.Get(first)!;
        Assert.Equal(T0.AddMinutes(30), finished.FinishedAt);
        Assert.Equal("2.1.0", finished.ClaudeCliVersion);
        Assert.Equal("standard", finished.ClaudeProfile);
        Assert.Equal("[\"Reddit ausgefallen\"]", finished.Notes);
    }

    [Fact]
    public void Checkpoints_starten_wiederholen_anhalten_abschliessen()
    {
        var runId = new RunRepository(Database).Add(new Run { Trigger = RunTrigger.Scheduled, CollectSince = T0, StartedAt = T0 });
        var repository = new RunStepRepository(Database);

        var whole = repository.Start(runId, "collect", "", T0);
        var part = repository.Start(runId, "collect", "source:12", T0);
        Assert.NotEqual(whole, part);
        Assert.Equal(2, repository.PauseRunning(runId));
        Assert.Equal(RunStepStatus.Paused, repository.Get(runId, "collect", "source:12")!.Status);

        Assert.True(repository.Finish(part, RunStepStatus.Failed, null, "Netz weg", T0.AddMinutes(1)));
        Assert.Equal(part, repository.Start(runId, "collect", "source:12", T0.AddMinutes(2)));
        var step = repository.Get(runId, "collect", "source:12")!;
        Assert.Equal(RunStepStatus.Running, step.Status);
        Assert.Equal(2, step.Attempts);
        Assert.Null(step.Error);
        Assert.Null(step.FinishedAt);
        Assert.Equal(T0.AddMinutes(2), step.StartedAt);

        Assert.True(repository.Finish(part, RunStepStatus.Done, "{\"n\":3}", null, T0.AddMinutes(3)));
        step = repository.Get(runId, "collect", "source:12")!;
        Assert.Equal(RunStepStatus.Done, step.Status);
        Assert.Equal("{\"n\":3}", step.Output);
        Assert.Equal(T0.AddMinutes(3), step.FinishedAt);

        Assert.Equal(1, repository.Get(runId, "collect")!.Attempts);
        Assert.Equal(["", "source:12"], repository.ListByRun(runId).Select(s => s.ItemKey));
        Assert.Null(repository.Get(runId, "script"));
    }

    [Fact]
    public void Claude_Aufrufe_werden_festgehalten()
    {
        var runId = new RunRepository(Database).Add(new Run { Trigger = RunTrigger.Manual, CollectSince = T0, StartedAt = T0 });
        var repository = new ClaudeCallRepository(Database);
        repository.Add(new ClaudeCallRecord
        {
            RunId = runId, Step = "score", Model = "claude-sonnet-5-5", InputTokens = 1000, OutputTokens = 200, CacheReadTokens = 50,
            CacheCreationTokens = 7, WebSearches = 2, WebFetches = 3, ReportedCostUsd = 0.012, DurationMs = 4500, NumTurns = 4,
            Outcome = ClaudeCallOutcome.Ok, At = T0,
        });
        repository.Add(new ClaudeCallRecord
        {
            Step = "brief", ItemKey = "project:1", Model = "m", Outcome = ClaudeCallOutcome.UsageLimit, At = T0.AddDays(1),
        });

        var call = Assert.Single(repository.ListByRun(runId));
        Assert.Equal(1000, call.InputTokens);
        Assert.Equal(7, call.CacheCreationTokens);
        Assert.Equal(3, call.WebFetches);
        Assert.Equal(0.012, call.ReportedCostUsd);
        Assert.Equal(ClaudeCallOutcome.Ok, call.Outcome);

        var later = Assert.Single(repository.ListBetween(T0.AddHours(1), T0.AddDays(2)));
        Assert.Null(later.RunId);
        Assert.Null(later.ReportedCostUsd);
        Assert.Equal(ClaudeCallOutcome.UsageLimit, later.Outcome);
    }

    [Fact]
    public void Verbrauchsbuch_summiert_den_Monat()
    {
        var repository = new UsageLedgerRepository(Database);
        repository.Add(Entry(UsageService.Elevenlabs, "2026-03", 1000, UsageEntryKind.Booked));
        repository.Add(Entry(UsageService.Elevenlabs, "2026-03", 500, UsageEntryKind.Reserved));
        repository.Add(Entry(UsageService.Elevenlabs, "2026-03", 200, UsageEntryKind.Reserved));
        repository.Add(Entry(UsageService.Elevenlabs, "2026-03", 200, UsageEntryKind.Released));
        repository.Add(Entry(UsageService.Elevenlabs, "2026-02", 9999, UsageEntryKind.Booked));
        repository.Add(Entry(UsageService.XApi, "2026-03", 1.5, UsageEntryKind.Booked));

        Assert.Equal(1500, repository.MonthlyUsage(UsageService.Elevenlabs, "2026-03"));
        Assert.Equal(1.5, repository.MonthlyUsage(UsageService.XApi, "2026-03"));
        Assert.Equal(0, repository.MonthlyUsage(UsageService.XApi, "2026-01"));
        Assert.Equal(4, repository.List(UsageService.Elevenlabs, "2026-03").Count);
        Assert.Equal(UsageEntryKind.Released, repository.List(UsageService.Elevenlabs, "2026-03")[3].Kind);
    }

    [Fact]
    public void Juengster_Termin_ignoriert_Laeufe_ohne_Termin()
    {
        var repository = new RunRepository(Database);
        Assert.Null(repository.GetLatestScheduledFor());

        var first = repository.Add(new Run { Trigger = RunTrigger.Scheduled, ScheduledFor = T0.AddDays(3), CollectSince = T0, StartedAt = T0 });
        repository.SetStatus(first, RunStatus.Succeeded, T0);
        var second = repository.Add(new Run { Trigger = RunTrigger.CatchUp, ScheduledFor = T0.AddDays(-4), CollectSince = T0, StartedAt = T0 });
        repository.SetStatus(second, RunStatus.Succeeded, T0);
        repository.Add(new Run { Trigger = RunTrigger.Manual, CollectSince = T0, StartedAt = T0.AddDays(5) });

        Assert.Equal(T0.AddDays(3), repository.GetLatestScheduledFor());
    }

    private static UsageEntry Entry(UsageService service, string month, double amount, UsageEntryKind kind) =>
        new() { Service = service, Month = month, Amount = amount, Kind = kind, Detail = "d", At = T0 };
}
