namespace Mitschnitt.Core.Channels;

/// <summary>Eine Quelle oder der Suchauftrag in der Abdeckung eines Kanals.</summary>
public sealed record CoverageRow
{
    /// <summary>Quelle; null beim Suchauftrag.</summary>
    public long? SourceId { get; init; }

    /// <summary>Anzeigename.</summary>
    public required string Name { get; init; }

    /// <summary>Quellentyp; null beim Suchauftrag.</summary>
    public string? Type { get; init; }

    /// <summary>Die Quelle gilt für alle Kanäle.</summary>
    public bool ForAll { get; init; }

    /// <summary>Gelieferte Fundstücke im Zeitraum.</summary>
    public required int Delivered { get; init; }

    /// <summary>Davon über der Schwelle dieses Kanals.</summary>
    public required int AboveThreshold { get; init; }

    /// <summary>Letzter erfolgreicher Abruf.</summary>
    public DateTimeOffset? LastSuccessAt { get; init; }

    /// <summary>Fehler des letzten Abrufs oder null.</summary>
    public string? LastError { get; init; }

    /// <summary><c>ERROR</c>, <c>SILENT</c>, <c>NOISY</c>, <c>OFF</c>, <c>BLOCKED</c>.</summary>
    public required IReadOnlyList<string> Flags { get; init; }
}
