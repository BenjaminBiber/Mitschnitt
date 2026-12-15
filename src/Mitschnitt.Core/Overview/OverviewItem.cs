namespace Mitschnitt.Core.Overview;

/// <summary>Meldung im Überblick (specs/002-themenkanaele/contracts/bridge.md › Überblick).</summary>
public sealed record OverviewItem
{
    /// <summary>Kandidat.</summary>
    public required long CandidateId { get; init; }

    /// <summary>Titel der Quelle.</summary>
    public required string Title { get; init; }

    /// <summary>Satz auf Deutsch oder null, wenn die Quelle zu wenig hergibt.</summary>
    public string? Sentence { get; init; }

    /// <summary>Adresse der ersten Fundstelle.</summary>
    public required string Url { get; init; }

    /// <summary>Erscheinungsdatum, ohne Angabe die erste Sichtung.</summary>
    public required DateTimeOffset Date { get; init; }

    /// <summary><see cref="Date"/> stammt von der Quelle.</summary>
    public required bool Dated { get; init; }

    /// <summary>Fundstellen, je Name eine.</summary>
    public required IReadOnlyList<OverviewSource> Sources { get; init; }

    /// <summary>Zahl unabhängiger Anbieter.</summary>
    public required int ProviderCount { get; init; }

    /// <summary>Neues zu einem behandelten Thema.</summary>
    public required bool IsUpdate { get; init; }

    /// <summary>Letzte Folge mit dieser Meldung oder null.</summary>
    public long? EpisodeId { get; init; }

    /// <summary>Titel dieser Folge.</summary>
    public string? EpisodeTitle { get; init; }

    /// <summary><c>UP</c>, <c>DOWN</c> oder null.</summary>
    public string? Rating { get; init; }

    /// <summary>Grund zu <c>DOWN</c>.</summary>
    public string? RatingReason { get; init; }

    /// <summary>Liegt als offener Tipp für die nächste Folge vor.</summary>
    public required bool Tipped { get; init; }
}
