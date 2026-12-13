namespace Mitschnitt.Core.Claude;

/// <summary>Erkennt Abo- und Ratenlimits (research.md › R3).</summary>
public static class UsageLimitDetector
{
    private static readonly string[] _phrases = ["usage limit", "rate limit", "limit reached"];

    /// <summary><c>true</c> bei <c>api_error_status</c> 429 oder einer Limit-Meldung in einem der Texte.</summary>
    public static bool IsUsageLimit(int? apiErrorStatus, params string?[] texts)
    {
        return apiErrorStatus == 429
            || texts.Any(text => text is not null
                && _phrases.Any(phrase => text.Contains(phrase, StringComparison.OrdinalIgnoreCase)));
    }
}
