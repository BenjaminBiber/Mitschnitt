namespace Mitschnitt.Core.Pipeline;

/// <summary>Grund, aus dem ein Lauf <c>PAUSED</c> ist.</summary>
public enum RunPauseReason
{
    /// <summary>Nutzungslimit des Claude-Abos erreicht.</summary>
    UsageLimit,

    /// <summary>Kein Netz.</summary>
    NoNetwork,
}
