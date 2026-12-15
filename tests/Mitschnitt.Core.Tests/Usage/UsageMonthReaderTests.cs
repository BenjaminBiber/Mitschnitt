using Mitschnitt.Core.Pipeline;
using Mitschnitt.Core.Settings;
using Mitschnitt.Core.Storage.Repositories;
using Mitschnitt.Core.Tests.Storage;
using Mitschnitt.Core.Usage;

namespace Mitschnitt.Core.Tests.Usage;

public sealed class UsageMonthReaderTests : TempDatabase
{
    private readonly FixedTime _time = new(new DateTimeOffset(2026, 3, 10, 12, 0, 0, TimeSpan.Zero));

    [Fact]
    public void Claude_je_Lauf_und_Schritt_neueste_Laeufe_zuerst()
    {
        var runs = new RunRepository(Database);
        var calls = new ClaudeCallRepository(Database);
        var early = runs.Add(new Run { Trigger = RunTrigger.Scheduled, CollectSince = T0, StartedAt = T0 });
        runs.SetStatus(early, RunStatus.Succeeded, T0.AddMinutes(9));
        var late = runs.Add(new Run { Trigger = RunTrigger.Manual, CollectSince = T0, StartedAt = T0.AddDays(3) });
        calls.Add(Call(early, PipelineSteps.Analyze, 100, 0.5, T0));
        calls.Add(Call(early, PipelineSteps.Prefilter, 10, null, T0));
        calls.Add(Call(early, PipelineSteps.Analyze, 50, 0.25, T0.AddMinutes(1)));
        calls.Add(Call(late, PipelineSteps.Select, 7, null, T0.AddDays(3)));
        calls.Add(Call(null, "BRIEF", 3, 1, T0.AddDays(4)));
        calls.Add(Call(early, PipelineSteps.Analyze, 999, 9, new DateTimeOffset(2026, 4, 1, 0, 0, 0, TimeSpan.Zero)));

        var report = Create().Get();

        Assert.Equal("2026-03", report.Month);
        Assert.Equal("2026-03", report.CurrentMonth);
        Assert.Equal(5, report.Claude.Calls);
        Assert.Equal(170, report.Claude.InputTokens);
        Assert.Equal(1.75, report.Claude.ReportedCostUsd);
        Assert.Equal([late, early, (long?)null], report.Claude.Runs.Select(r => r.RunId));

        var first = report.Claude.Runs[1];
        Assert.Equal("SUCCEEDED", first.Status);
        Assert.Equal(T0, first.StartedAt);
        Assert.Equal(3, first.Calls);
        Assert.Equal(0.75, first.ReportedCostUsd);
        Assert.Equal([PipelineSteps.Prefilter, PipelineSteps.Analyze], first.Steps.Select(s => s.Step));
        Assert.Equal(2, first.Steps[1].Calls);
        Assert.Null(report.Claude.Runs[0].ReportedCostUsd);
        Assert.Null(report.Claude.Runs[2].Status);
    }

    [Fact]
    public void Getrennt_nach_Laufart_und_zusammen()
    {
        var runs = new RunRepository(Database);
        var calls = new ClaudeCallRepository(Database);
        long Run(RunKind kind, int day)
        {
            var id = runs.Add(new Run { Kind = kind, Trigger = RunTrigger.Scheduled, CollectSince = T0, StartedAt = T0.AddDays(day) });
            runs.SetStatus(id, RunStatus.Succeeded, T0.AddDays(day));
            return id;
        }

        var overviews = new[] { Run(RunKind.Overview, 0), Run(RunKind.Overview, 1) };
        calls.Add(Call(overviews[0], PipelineSteps.Prefilter, 10, 0.1, T0));
        calls.Add(Call(overviews[1], PipelineSteps.Prefilter, 20, 0.2, T0));
        calls.Add(Call(Run(RunKind.Podcast, 2), PipelineSteps.Script, 100, 3, T0));
        calls.Add(Call(null, "BRIEF", 5, null, T0));

        var claude = Create().Get().Claude;

        Assert.Equal(["PODCAST", "OVERVIEW", null], claude.ByKind.Select(k => k.Kind));
        Assert.Equal([1, 2, 0], claude.ByKind.Select(k => k.Runs));
        Assert.Equal([100L, 30L, 5L], claude.ByKind.Select(k => k.InputTokens));
        Assert.Equal(0.3, claude.ByKind[1].ReportedCostUsd!.Value, 6);
        Assert.Null(claude.ByKind[2].ReportedCostUsd);
        Assert.Equal(claude.Calls, claude.ByKind.Sum(k => k.Calls));
        Assert.Equal([null, "OVERVIEW", "OVERVIEW", "PODCAST"], claude.Runs.Select(r => r.Kind).Order());
    }

    [Fact]
    public void Anderer_Monat_zeigt_dessen_Verbrauch_und_Limits()
    {
        var calls = new ClaudeCallRepository(Database);
        calls.Add(Call(null, "BRIEF", 3, 1, T0));
        var reader = Create(new LimitSettings { ElevenLabsCreditsPerMonth = 10000, XUsdPerMonth = 10, WarnAtPercent = 80 }, out var ledger);
        ledger.Book(ledger.Reserve(UsageService.Elevenlabs, 8200)!, 8200);
        _time.Now = new DateTimeOffset(2026, 4, 2, 12, 0, 0, TimeSpan.Zero);
        ledger.Book(ledger.Reserve(UsageService.XApi, 2.5)!, 2.5);

        var april = reader.Get();
        var march = reader.Get("2026-03");

        Assert.Equal("2026-04", april.Month);
        Assert.Equal(0, april.Claude.Calls);
        Assert.Empty(april.Claude.Runs);
        Assert.Null(april.Claude.ReportedCostUsd);
        Assert.Equal(1, march.Claude.Calls);
        Assert.Equal("2026-04", march.CurrentMonth);

        var elevenLabs = Assert.Single(march.Services, s => s.Service == "ELEVENLABS");
        Assert.Equal("CREDITS", elevenLabs.Unit);
        Assert.Equal(8200, elevenLabs.Used);
        Assert.Equal(10000, elevenLabs.Limit);
        Assert.Equal(82, elevenLabs.Percent);
        Assert.Equal(80, elevenLabs.WarnAtPercent);
        Assert.True(elevenLabs.WarningReached);
        Assert.Equal(0, Assert.Single(april.Services, s => s.Service == "ELEVENLABS").Used);

        var x = Assert.Single(april.Services, s => s.Service == "X_API");
        Assert.Equal("USD", x.Unit);
        Assert.Equal(25, x.Percent);
        Assert.False(x.WarningReached);
    }

    [Fact]
    public void Warnung_als_Ereignis_mit_Prozent_einmal_je_Monat()
    {
        var reader = Create(new LimitSettings { ElevenLabsCreditsPerMonth = 10000 }, out var ledger);
        var raised = new List<UsageStatus>();
        ledger.WarningDue += (_, status) => raised.Add(status);

        ledger.Book(ledger.Reserve(UsageService.Elevenlabs, 7000)!, 7000);
        Assert.Empty(raised);
        ledger.Book(ledger.Reserve(UsageService.Elevenlabs, 1250)!, 1250);
        ledger.Book(ledger.Reserve(UsageService.Elevenlabs, 500)!, 500);

        var status = Assert.Single(raised);
        Assert.Equal(new UsageWarningPayload("ELEVENLABS", 82), UsageWarningPayload.From(status));
        Assert.True(reader.Get().Services[0].WarningReached);
    }

    [Fact]
    public void Warnung_bei_Limit_null_hat_0_Prozent()
    {
        var status = new UsageStatus(UsageService.XApi, "2026-03", 1, 0, true);
        Assert.Equal(new UsageWarningPayload("X_API", 0), UsageWarningPayload.From(status));
    }

    private UsageMonthReader Create(LimitSettings? settings = null) => Create(settings, out _);

    private UsageMonthReader Create(LimitSettings? settings, out UsageLedger ledger)
    {
        var policy = new LimitPolicy(settings ?? new LimitSettings());
        ledger = new UsageLedger(new UsageLedgerRepository(Database), new ClaudeCallRepository(Database), policy, _time);
        return new UsageMonthReader(ledger, new RunRepository(Database), policy);
    }

    private static ClaudeCallRecord Call(long? runId, string step, long inputTokens, double? cost, DateTimeOffset at) => new()
    {
        RunId = runId, Step = step, Model = "opus", InputTokens = inputTokens, WebSearches = 1, ReportedCostUsd = cost, DurationMs = 1000,
        Outcome = ClaudeCallOutcome.Ok, At = at,
    };

    private sealed class FixedTime(DateTimeOffset now) : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = now;

        public override DateTimeOffset GetUtcNow() => Now;

        public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;
    }
}
