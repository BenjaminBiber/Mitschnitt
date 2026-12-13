namespace Mitschnitt.Core.Claude;

/// <summary>Ergebnis der Vorprüfung (contracts/claude-aufruf.md › Vorprüfung).</summary>
/// <param name="Version">Ausgabe von <c>claude --version</c>, z. B. <c>2.1.302</c>; <c>null</c>, wenn nicht ermittelbar.</param>
/// <param name="Kind">Klassifikation des Probeaufrufs; <see cref="ClaudeOutcomeKind.Ok"/> heißt bereit.</param>
/// <param name="Message">Hinweis bei einem Fehler.</param>
public sealed record ClaudePreflightResult(string? Version, ClaudeOutcomeKind Kind, string? Message);
