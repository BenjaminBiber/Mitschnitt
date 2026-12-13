namespace Mitschnitt.Core.Pipeline;

/// <summary>Ausgang von <see cref="RunLauncher.TryRetry"/> („Lauf erneut anstoßen“, Bridge <c>run.retry</c>).</summary>
public enum RunRetryResult
{
    /// <summary>Der pausierte bzw. offene Lauf macht sofort einen neuen Versuch am letzten Checkpoint.</summary>
    Resumed,

    /// <summary>Kein Lauf war aktiv; ein neuer manueller Lauf wurde gestartet.</summary>
    Started,

    /// <summary>Ein Lauf arbeitet gerade (nicht pausiert) oder die App wird beendet; nichts geändert.</summary>
    Busy,
}
