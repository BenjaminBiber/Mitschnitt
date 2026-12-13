namespace Mitschnitt.Core.Usage;

/// <summary>Antwort von <c>usage.month</c>: Claude je Lauf und Schritt, ElevenLabs und X gegen Limit.</summary>
public sealed record UsageMonthReport
{
    /// <summary>Gewählter Monat <c>YYYY-MM</c> (Ortszeit).</summary>
    public required string Month { get; init; }

    /// <summary>Aktueller Monat <c>YYYY-MM</c>; ein späterer ist nicht wählbar.</summary>
    public required string CurrentMonth { get; init; }

    /// <summary>Claude-Verbrauch.</summary>
    public required ClaudeMonthView Claude { get; init; }

    /// <summary>ElevenLabs und X-API gegen ihr Limit.</summary>
    public required IReadOnlyList<ServiceUsageView> Services { get; init; }
}
