using Microsoft.Extensions.Time.Testing;
using Mitschnitt.Core.Settings;
using Mitschnitt.Core.Speech;
using Mitschnitt.Core.Storage.Repositories;
using Mitschnitt.Core.Tests.Storage;

namespace Mitschnitt.Core.Tests.Speech;

public sealed class CharacterBudgetTests : TempDatabase
{
    [Theory]
    [InlineData(56000, 1, 0.40, 6200)]
    [InlineData(4000, 2, 0.40, 4750)]
    [InlineData(4000, 4, 0.50, 1900)]
    [InlineData(0, 3, 0.40, 0)]
    [InlineData(-50, 3, 0.40, 0)]
    public void TotalFollowsFormula(double restCredits, int restRuns, double creditsPerChar, int expected) =>
        Assert.Equal(expected, CharacterBudget.Total(6200, restCredits, restRuns, creditsPerChar));

    [Fact]
    public void TotalTreatsZeroRunsAsOne() =>
        Assert.Equal(CharacterBudget.Total(20000, 1000, 1, 0.5), CharacterBudget.Total(20000, 1000, 0, 0.5));

    [Fact]
    public void LearnsFromReleaseBookPairsInWindow()
    {
        var since = T0.AddDays(-60);
        UsageEntry E(int id, UsageEntryKind kind, double amount, DateTimeOffset at, string detail = "text-to-dialogue") => new()
        {
            Id = id, Service = UsageService.Elevenlabs, Month = "2026-02", Amount = amount, Kind = kind, Detail = detail, At = at,
        };
        var entries = new[]
        {
            E(1, UsageEntryKind.Reserved, 1000, T0.AddDays(-1)),
            E(2, UsageEntryKind.Released, 1000, T0.AddDays(-1)),
            E(3, UsageEntryKind.Booked, 300, T0.AddDays(-1)),
            E(4, UsageEntryKind.Reserved, 1000, T0.AddDays(-2)),
            E(5, UsageEntryKind.Released, 1000, T0.AddDays(-2), "text-to-dialogue fehlgeschlagen"),
            E(6, UsageEntryKind.Released, 1000, T0.AddDays(-90)),
            E(7, UsageEntryKind.Booked, 1500, T0.AddDays(-90)),
            E(8, UsageEntryKind.Released, 1000, T0),
            E(9, UsageEntryKind.Booked, 500, T0),
        };

        Assert.Equal(0.4, CharacterBudget.LearnCreditsPerChar(entries, since), 6);
    }

    [Fact]
    public void LearnedValueIsClampedAndDefaults()
    {
        Assert.Equal(CharacterBudget.DefaultCreditsPerChar, CharacterBudget.LearnCreditsPerChar([], T0));
        UsageEntry E(int id, UsageEntryKind kind, double amount) => new()
        {
            Id = id, Service = UsageService.Elevenlabs, Month = "2026-03", Amount = amount, Kind = kind, Detail = "text-to-dialogue", At = T0.AddSeconds(id),
        };
        Assert.Equal(CharacterBudget.MaxCreditsPerChar, CharacterBudget.LearnCreditsPerChar([E(1, UsageEntryKind.Released, 100), E(2, UsageEntryKind.Booked, 900)], T0));
        Assert.Equal(CharacterBudget.MinCreditsPerChar, CharacterBudget.LearnCreditsPerChar([E(1, UsageEntryKind.Released, 1000), E(2, UsageEntryKind.Booked, 1)], T0));
    }

    [Fact]
    public void ForRunUsesRestCreditsAndRemainingRunsOfMonth()
    {
        // T0 = So 1.3.2026 08:30 UTC; Termine Di/Fr → 3, 6, 10, 13, 17, 20, 24, 27, 31 = 9 weitere Läufe, mit diesem 10.
        var time = new FakeTimeProvider(T0);
        var ledger = new UsageLedgerRepository(Database);
        ledger.Add(new UsageEntry { Service = UsageService.Elevenlabs, Month = "2026-03", Amount = 16000, Kind = UsageEntryKind.Booked, Detail = "x", At = T0 });
        var budget = new CharacterBudget(ledger, time, TimeZoneInfo.Utc);
        var settings = new AppSettings { MaxEpisodeChars = 20000 };

        // floor(40000 × 0,95 / 10 / 0,40) = 9500
        Assert.Equal(9500, budget.ForRun(settings));
    }

    [Fact]
    public void ForRunWithoutElevenLabsIsMaxEpisodeChars()
    {
        var budget = new CharacterBudget(new UsageLedgerRepository(Database), new FakeTimeProvider(T0), TimeZoneInfo.Utc);
        var settings = new AppSettings { Speech = new SpeechSettings { Provider = SpeechProvider.Windows } };

        Assert.Equal(settings.MaxEpisodeChars, budget.ForRun(settings));
    }
}
