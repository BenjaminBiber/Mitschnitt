using Mitschnitt.Core.Storage.Repositories;

namespace Mitschnitt.Core.Sources;

/// <summary>
/// Ergebnis eines API-Abrufs einer Quelle: neue Fundstücke, der fortgeschriebene Cursor
/// (unverändert, wenn nichts abgerufen wurde) und ggf. ein Hinweis für den Lauf.
/// </summary>
public sealed record ApiFetchResult(IReadOnlyList<Finding> Findings, string? Cursor, string? Notice = null)
{
    /// <summary>Kein Abruf; Cursor bleibt, Hinweis erklärt den Grund.</summary>
    public static ApiFetchResult Skipped(string? cursor, string notice) => new([], cursor, notice);
}
