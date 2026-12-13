namespace Mitschnitt.Core.Claude;

/// <summary>Klassifikation eines Claude-Aufrufs (contracts/claude-aufruf.md › Klassifikation).</summary>
public enum ClaudeOutcomeKind
{
    /// <summary><c>is_error:false</c> und das Ergebnis besteht das Schema.</summary>
    Ok,

    /// <summary>Ergebnis fehlt oder verletzt das Schema.</summary>
    SchemaError,

    /// <summary>Anmeldung fehlt oder ist abgelaufen.</summary>
    Auth,

    /// <summary>Prozess nicht startbar oder Programm nicht gefunden.</summary>
    NotInstalled,

    /// <summary>Abo- oder Ratenlimit erreicht.</summary>
    UsageLimit,

    /// <summary>Zeitgrenze überschritten, Prozessbaum beendet.</summary>
    Timeout,

    /// <summary>Sonstiger Fehler.</summary>
    Error,
}
