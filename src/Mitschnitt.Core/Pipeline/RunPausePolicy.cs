namespace Mitschnitt.Core.Pipeline;

/// <summary>Wartezeiten eines angehaltenen Laufs (research R3, contracts/pipeline-schritte.md › PRECHECK).</summary>
public sealed record RunPausePolicy
{
    /// <summary>Neuer Versuch nach Abo-Limit.</summary>
    public TimeSpan UsageLimitRetry { get; init; } = TimeSpan.FromMinutes(30);

    /// <summary>Neuer Versuch ohne Netz.</summary>
    public TimeSpan NoNetworkRetry { get; init; } = TimeSpan.FromMinutes(10);

    /// <summary>Höchstens so lange wird ohne Netz gewartet; danach endet der Lauf wie ein verpasster Termin.</summary>
    public TimeSpan NoNetworkMaxWait { get; init; } = TimeSpan.FromHours(3);

    /// <summary>Wartezeit bis zum nächsten Versuch.</summary>
    public TimeSpan RetryAfter(RunPauseReason reason) =>
        reason == RunPauseReason.NoNetwork ? NoNetworkRetry : UsageLimitRetry;
}
