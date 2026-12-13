using Mitschnitt.Core.Claude;

namespace Mitschnitt.Core.Pipeline;

/// <summary>Ein Schritt kann vorübergehend nicht weiter: der Lauf wird angehalten und am Checkpoint fortgesetzt.</summary>
public sealed class RunPauseException : Exception
{
    /// <summary>Erstellt die Ausnahme mit Grund und verständlicher Meldung.</summary>
    public RunPauseException(RunPauseReason reason, string message)
        : base(message)
    {
        Reason = reason;
    }

    /// <summary>Grund der Pause.</summary>
    public RunPauseReason Reason { get; }

    /// <summary>Hält den Lauf an, wenn <paramref name="outcome"/> am Abo-Limit gescheitert ist.</summary>
    /// <exception cref="RunPauseException">Bei <see cref="ClaudeOutcomeKind.UsageLimit"/>.</exception>
    public static void ThrowIfUsageLimit(ClaudeOutcome outcome)
    {
        ArgumentNullException.ThrowIfNull(outcome);
        if (outcome.Kind == ClaudeOutcomeKind.UsageLimit)
        {
            throw new RunPauseException(
                RunPauseReason.UsageLimit,
                "Nutzungslimit des Claude-Abos erreicht – der Lauf wird automatisch fortgesetzt.");
        }
    }
}
