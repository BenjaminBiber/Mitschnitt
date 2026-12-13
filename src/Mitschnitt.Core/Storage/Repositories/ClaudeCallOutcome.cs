namespace Mitschnitt.Core.Storage.Repositories;

/// <summary>Ergebnis eines Claude-Aufrufs (<c>claude_calls.outcome</c>).</summary>
public enum ClaudeCallOutcome
{
    /// <summary>Erfolgreich.</summary>
    Ok,

    /// <summary>Antwort passte nicht zum Schema.</summary>
    SchemaError,

    /// <summary>Anmeldung fehlt.</summary>
    Auth,

    /// <summary>Abo-Limit erreicht.</summary>
    UsageLimit,

    /// <summary>Zeitüberschreitung.</summary>
    Timeout,

    /// <summary>Sonstiger Fehler.</summary>
    Error,
}
