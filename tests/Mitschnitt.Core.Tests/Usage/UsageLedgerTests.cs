using Mitschnitt.Core.Settings;
using Mitschnitt.Core.Storage.Repositories;
using Mitschnitt.Core.Tests.Storage;
using Mitschnitt.Core.Usage;

namespace Mitschnitt.Core.Tests.Usage;

public sealed class UsageLedgerTests : TempDatabase
{
    private readonly FixedTime _time = new(new DateTimeOffset(2026, 3, 10, 12, 0, 0, TimeSpan.Zero));

    private UsageLedger Create(LimitSettings? settings = null) => new(
        new UsageLedgerRepository(Database), new ClaudeCallRepository(Database), new LimitPolicy(settings ?? new LimitSettings()), _time);

    [Fact]
    public void Reservieren_Buchen_Freigeben()
    {
        var ledger = Create();

        var first = ledger.Reserve(UsageService.Elevenlabs, 6000, detail: "Folge 1")!;
        Assert.Equal("2026-03", first.Month);
        Assert.Equal(6000, ledger.Used(UsageService.Elevenlabs));

        var booked = ledger.Book(first, 5500);
        Assert.Equal(5500, booked.Used);
        Assert.Equal(56000, booked.Limit);

        var second = ledger.Reserve(UsageService.Elevenlabs, 3000)!;
        Assert.Equal(8500, ledger.Used(UsageService.Elevenlabs));
        Assert.Equal(5500, ledger.Release(second).Used);
        Assert.Equal(50500, ledger.Remaining(UsageService.Elevenlabs));
        Assert.Equal(0, ledger.Used(UsageService.XApi));
    }

    [Fact]
    public void Hartes_Limit_wird_nie_ueberschritten()
    {
        var ledger = Create(new LimitSettings { XUsdPerMonth = 10 });

        var reservation = ledger.Reserve(UsageService.XApi, 9.5)!;
        Assert.False(ledger.CanSpend(UsageService.XApi, 1));
        Assert.Null(ledger.Reserve(UsageService.XApi, 1));
        Assert.Equal(9.5, ledger.Used(UsageService.XApi));

        ledger.Book(reservation, 9);
        Assert.True(ledger.CanSpend(UsageService.XApi, 1));
        Assert.NotNull(ledger.Reserve(UsageService.XApi, 1));
        Assert.Null(ledger.Reserve(UsageService.XApi, 0.01));
    }

    [Fact]
    public void Neuer_Monat_beginnt_mit_vollem_Kontingent()
    {
        var ledger = Create(new LimitSettings { XUsdPerMonth = 10 });
        ledger.Book(ledger.Reserve(UsageService.XApi, 10)!, 10);
        Assert.Null(ledger.Reserve(UsageService.XApi, 1));

        _time.Now = new DateTimeOffset(2026, 4, 2, 12, 0, 0, TimeSpan.Zero);
        Assert.Equal("2026-04", ledger.CurrentMonth());
        Assert.NotNull(ledger.Reserve(UsageService.XApi, 1));
    }

    [Fact]
    public void Warnung_einmal_je_Monat_und_Dienst_bei_80_Prozent()
    {
        var ledger = Create(new LimitSettings { ElevenLabsCreditsPerMonth = 10000, XUsdPerMonth = 10 });

        Assert.False(ledger.Book(ledger.Reserve(UsageService.Elevenlabs, 7000)!, 7000).WarningDue);
        Assert.True(ledger.Book(ledger.Reserve(UsageService.Elevenlabs, 1500)!, 1000).WarningDue);
        Assert.False(ledger.Book(ledger.Reserve(UsageService.Elevenlabs, 500)!, 500).WarningDue);
        Assert.False(ledger.Release(ledger.Reserve(UsageService.Elevenlabs, 100)!).WarningDue);

        Assert.True(ledger.Book(ledger.Reserve(UsageService.XApi, 9)!, 8).WarningDue);

        _time.Now = new DateTimeOffset(2026, 4, 2, 12, 0, 0, TimeSpan.Zero);
        Assert.True(ledger.Book(ledger.Reserve(UsageService.Elevenlabs, 9000)!, 8000).WarningDue);
    }

    [Fact]
    public void Vormerkung_allein_loest_keine_Warnung_aus()
    {
        var ledger = Create(new LimitSettings { ElevenLabsCreditsPerMonth = 10000 });

        var reservation = ledger.Reserve(UsageService.Elevenlabs, 9000)!;
        Assert.False(ledger.Release(reservation).WarningDue);
        Assert.False(ledger.Book(ledger.Reserve(UsageService.Elevenlabs, 9000)!, 1000).WarningDue);
    }

    [Fact]
    public void Claude_Monatssumme_ohne_Grenze()
    {
        var calls = new ClaudeCallRepository(Database);
        var march = new DateTimeOffset(2026, 3, 5, 9, 0, 0, TimeSpan.Zero);
        for (var i = 0; i < 3; i++)
        {
            calls.Add(new ClaudeCallRecord
            {
                Step = "analyse", Model = "opus", InputTokens = 1_000_000, OutputTokens = 200_000, CacheReadTokens = 10,
                CacheCreationTokens = 5, ReportedCostUsd = 500, DurationMs = 60_000, Outcome = ClaudeCallOutcome.Ok, At = march.AddHours(i),
            });
        }

        calls.Add(new ClaudeCallRecord { Step = "brief", Model = "sonnet", Outcome = ClaudeCallOutcome.Error, At = march });
        calls.Add(new ClaudeCallRecord
        {
            Step = "brief", Model = "sonnet", ReportedCostUsd = 1, Outcome = ClaudeCallOutcome.Ok, At = new DateTimeOffset(2026, 4, 1, 0, 0, 0, TimeSpan.Zero),
        });

        var summary = Create().ClaudeMonth();

        Assert.Equal(new ClaudeMonthSummary("2026-03", 4, 3_000_000, 600_000, 30, 15, 1500, 180_000), summary);
        Assert.Equal(1, Create().ClaudeMonth("2026-04").Calls);
    }

    [Fact]
    public void LimitPolicy_rechnet_Schwelle_und_Rest()
    {
        var policy = new LimitPolicy(new LimitSettings { ElevenLabsCreditsPerMonth = 56000, XUsdPerMonth = 10, WarnAtPercent = 80 });

        Assert.Equal(44800, policy.WarnThreshold(UsageService.Elevenlabs));
        Assert.Equal(8, policy.WarnThreshold(UsageService.XApi));
        Assert.True(policy.Allows(UsageService.XApi, 4, 6));
        Assert.False(policy.Allows(UsageService.XApi, 4, 6.01));
        Assert.False(policy.Allows(UsageService.XApi, 0, -1));
        Assert.Equal(0, policy.Remaining(UsageService.XApi, 12));
    }

    private sealed class FixedTime(DateTimeOffset now) : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = now;

        public override DateTimeOffset GetUtcNow() => Now;

        public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;
    }
}
