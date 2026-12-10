using NewsPlug.Core.Claude;
using NewsPlug.Core.Storage.Repositories;

namespace NewsPlug.Core.Sources;

/// <summary>Ergebnis einer Websuche je Quelle: übernommene Fundstücke und das Ergebnis des Aufrufs.</summary>
public sealed record WebSearchResult(IReadOnlyList<Finding> Findings, ClaudeOutcome Outcome)
{
    /// <summary>true, wenn der Aufruf fehlgeschlagen ist (Quelle gilt als leer).</summary>
    public bool Failed => Outcome.Kind != ClaudeOutcomeKind.Ok;
}
