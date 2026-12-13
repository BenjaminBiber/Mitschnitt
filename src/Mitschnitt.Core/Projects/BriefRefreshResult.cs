using Mitschnitt.Core.Claude;
using Mitschnitt.Core.Storage.Repositories;

namespace Mitschnitt.Core.Projects;

/// <summary>Ergebnis einer Steckbrief-Aktualisierung.</summary>
/// <param name="Status">Zustand des Steckbriefs danach.</param>
/// <param name="Outcome">Klassifikation des letzten Claude-Aufrufs; <c>null</c>, wenn keiner stattfand.</param>
/// <param name="Message">Hinweis bei Fehlschlag.</param>
public sealed record BriefRefreshResult(BriefStatus Status, ClaudeOutcomeKind? Outcome, string? Message = null);
