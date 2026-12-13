using Mitschnitt.Core.Claude;

namespace Mitschnitt.Core.Tests.Claude;

public sealed class UsageLimitDetectorTests
{
    [Theory]
    [InlineData(429, null, true)]
    [InlineData(null, "Claude AI usage limit reached|1765400000", true)]
    [InlineData(null, "API Error: Rate limit exceeded", true)]
    [InlineData(500, "5-hour limit reached ∙ resets 3pm", true)]
    [InlineData(500, "Internal server error", false)]
    [InlineData(null, null, false)]
    public void Erkennt_Limit(int? status, string? text, bool expected)
    {
        Assert.Equal(expected, UsageLimitDetector.IsUsageLimit(status, text));
    }

    [Fact]
    public void Prueft_alle_Texte()
    {
        Assert.True(UsageLimitDetector.IsUsageLimit(null, "", null, "usage limit"));
    }
}
