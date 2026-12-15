namespace Mitschnitt.Core.Sources;

/// <summary>
/// Ein Quellenvorschlag für die Oberfläche (<c>sources.suggestions</c>, <c>sources.suggestWithClaude</c>); Typ und Zugang
/// als Text.
/// </summary>
public sealed record SourceSuggestion
{
    /// <summary>Typ, z. B. <c>FEED</c>.</summary>
    public required string Type { get; init; }

    /// <summary>Bereinigter Wert.</summary>
    public required string Value { get; init; }

    /// <summary>Anzeigename.</summary>
    public required string Label { get; init; }

    /// <summary>Kanäle, für die die Quelle vorgeschlagen wird; leer ohne Bezug zu einem Kanal.</summary>
    public IReadOnlyList<long> ChannelIds { get; init; } = [];

    /// <summary>Gewählte Kacheln, zu denen der Vorschlag passt; leer bei allgemeinen Quellen der Vorlage.</summary>
    public required IReadOnlyList<string> Tiles { get; init; }

    /// <summary><c>free</c>, <c>partial</c> oder <c>paid</c>.</summary>
    public required string Access { get; init; }

    /// <summary>Kurze Begründung.</summary>
    public required string Reason { get; init; }

    /// <summary>Adresse wurde vor der Aufnahme in den Katalog abgerufen.</summary>
    public required bool Checked { get; init; }

    /// <summary>Showcase-Voreinstellung.</summary>
    public required bool IsShowcaseSource { get; init; }

    /// <summary>Die Quelle ist schon eingetragen.</summary>
    public required bool Exists { get; init; }

    /// <summary>Nur bei Vorschlägen von Claude: Ergebnis der Prüfung durch die App (<see cref="ISourceProbe"/>).</summary>
    public ProbeResult? Probe { get; init; }
}
