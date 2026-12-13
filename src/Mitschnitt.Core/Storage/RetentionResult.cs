namespace Mitschnitt.Core.Storage;

/// <summary>Ergebnis eines Aufräumdurchlaufs des <see cref="RetentionService"/>.</summary>
/// <param name="FindingsDeleted">Zahl gelöschter Fundstücke.</param>
/// <param name="WorkFoldersDeleted">Zahl entfernter Arbeitsordner von Läufen.</param>
public sealed record RetentionResult(int FindingsDeleted, int WorkFoldersDeleted);
