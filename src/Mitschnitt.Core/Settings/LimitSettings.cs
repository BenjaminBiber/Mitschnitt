namespace Mitschnitt.Core.Settings;

/// <summary>Kostengrenzen.</summary>
public sealed record LimitSettings
{
    /// <summary>ElevenLabs-Credits je Monat.</summary>
    public int ElevenLabsCreditsPerMonth { get; init; } = 56000;

    /// <summary>X-API-Budget in USD je Monat.</summary>
    public decimal XUsdPerMonth { get; init; } = 10;

    /// <summary>Warnschwelle in Prozent (1–100).</summary>
    public int WarnAtPercent { get; init; } = 80;
}
