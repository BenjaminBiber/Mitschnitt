using Mitschnitt.Core.Storage.Repositories;

namespace Mitschnitt.Core.Tests.Storage;

public sealed class DbValueTests
{
    [Theory]
    [InlineData(SourceType.HnStories, "HN_STORIES")]
    [InlineData(SourceType.XAccount, "X_ACCOUNT")]
    [InlineData(SourceType.YoutubeChannel, "YOUTUBE_CHANNEL")]
    [InlineData(SourceType.Feed, "FEED")]
    public void Enum_wird_als_Grossbuchstaben_mit_Unterstrich_gespeichert(SourceType value, string text)
    {
        Assert.Equal(text, DbValue.FromEnum(value));
        Assert.Equal(value, DbValue.ToEnum<SourceType>(text));
    }

    [Fact]
    public void Alle_Enum_Werte_passen_zu_den_CHECK_Werten_der_Migration()
    {
        Assert.Equal(["NEW", "SCORED", "REJECTED", "SELECTED", "DROPPED", "COVERED"], Texts<CandidateStatus>());
        Assert.Equal(["RUNNING", "PAUSED", "SUCCEEDED", "PARTIAL", "NOTHING", "FAILED", "BLOCKED"], Texts<RunStatus>());
        Assert.Equal(["PENDING", "RUNNING", "PAUSED", "DONE", "SKIPPED", "FAILED"], Texts<RunStepStatus>());
        Assert.Equal(["OPEN", "TAKEN", "REJECTED"], Texts<TipStatus>());
        Assert.Equal(["PENDING", "READY", "STALE", "FAILED"], Texts<BriefStatus>());
        Assert.Equal(["FULL", "SHORT", "NOTHING"], Texts<EpisodeKind>());
        Assert.Equal(["SCHEDULED", "CATCH_UP", "MANUAL"], Texts<RunTrigger>());
        Assert.Equal(["DIRECT", "WEB_SEARCH", "X_API", "REDDIT_API", "TIP"], Texts<FetchPath>());
        Assert.Equal(["OK", "SCHEMA_ERROR", "AUTH", "USAGE_LIMIT", "TIMEOUT", "ERROR"], Texts<ClaudeCallOutcome>());
        Assert.Equal(["ELEVENLABS", "X_API"], Texts<UsageService>());
        Assert.Equal(["ELEVENLABS", "WINDOWS"], Texts<AudioVoice>());
    }

    [Fact]
    public void Unbekannter_Text_wirft()
    {
        Assert.Throws<FormatException>(() => DbValue.ToEnum<TipStatus>("open"));
    }

    [Fact]
    public void Zeit_wird_als_UTC_mit_Millisekunden_gespeichert()
    {
        var local = new DateTimeOffset(2026, 3, 1, 10, 0, 0, 123, TimeSpan.FromHours(2));
        Assert.Equal("2026-03-01T08:00:00.123Z", DbValue.FromTime(local));
        Assert.Equal(local, DbValue.ToTime("2026-03-01T08:00:00.123Z"));
        Assert.Equal(TimeSpan.Zero, DbValue.ToTime("2026-01-01T00:00:00Z").Offset);
    }

    private static string[] Texts<TEnum>() where TEnum : struct, Enum =>
        Enum.GetValues<TEnum>().Select(DbValue.FromEnum).ToArray();
}
