using Mitschnitt.Core.Selection;
using Mitschnitt.Core.Storage.Repositories;

namespace Mitschnitt.Core.Tests.Selection;

public sealed class FreshnessFilterTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 8, 8, 0, 0, TimeSpan.Zero);

    [Theory]
    [InlineData("2026-12-08T07:00:00Z", false)]
    [InlineData("2026-12-02T08:00:00Z", false)]
    [InlineData("2026-12-01T08:00:00Z", false)]
    [InlineData("2026-12-01T07:59:59Z", true)]
    [InlineData("2025-08-05", true)]
    public void Prueft_das_Alter(string value, bool expected) =>
        Assert.Equal(expected, FreshnessFilter.IsTooOld(value, Now, 7));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("kein Datum")]
    public void Ohne_lesbares_Datum_nie_zu_alt(string? value) =>
        Assert.False(FreshnessFilter.IsTooOld(value, Now, 7));

    [Fact]
    public void Tipps_sind_ausgenommen_und_Fundstuecke_ohne_Datum_bleiben()
    {
        var old = Now.AddDays(-30);
        var findings = new[]
        {
            Finding(1, 5, old, FetchPath.Direct),
            Finding(2, null, old, FetchPath.Tip),
            Finding(3, 5, null, FetchPath.Direct),
            Finding(4, 5, Now.AddDays(-1), FetchPath.WebSearch),
        };

        var fresh = FreshnessFilter.Fresh(findings, Now, 7).Select(f => f.Id);

        Assert.Equal([2L, 3L, 4L], fresh);
    }

    private static Finding Finding(long id, long? sourceId, DateTimeOffset? publishedAt, FetchPath path) => new()
    {
        Id = id,
        SourceId = sourceId,
        ExternalId = id.ToString(System.Globalization.CultureInfo.InvariantCulture),
        Url = "https://example.com/" + id,
        Title = "t",
        Text = "x",
        PublishedAt = publishedAt,
        FetchPath = path,
        FirstSeenAt = Now,
    };
}
