using Mitschnitt.Core.Storage.Repositories;

namespace Mitschnitt.Core.Sources;

/// <summary>Ergebnis eines Abrufs: neue Fundstücke und der Cursor für den nächsten Abruf.</summary>
public sealed record SourceFetchResult(IReadOnlyList<Finding> Findings, string? Cursor);
