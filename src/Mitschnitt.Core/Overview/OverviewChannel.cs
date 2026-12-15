namespace Mitschnitt.Core.Overview;

/// <summary>Ein Kanal im Überblick mit seinen besten Meldungen.</summary>
public sealed record OverviewChannel
{
    /// <summary>Kanal.</summary>
    public required long Id { get; init; }

    /// <summary>Name.</summary>
    public required string Name { get; init; }

    /// <summary>Aktiv; pausierte Kanäle haben keine Meldungen.</summary>
    public required bool Active { get; init; }

    /// <summary>Weder Quelle noch Suchauftrag.</summary>
    public required bool Unsupplied { get; init; }

    /// <summary>Zahl der Meldungen vor dem Kürzen auf die Höchstzahl.</summary>
    public required int Total { get; init; }

    /// <summary>Meldungen in Rangfolge.</summary>
    public required IReadOnlyList<OverviewItem> Items { get; init; }
}
