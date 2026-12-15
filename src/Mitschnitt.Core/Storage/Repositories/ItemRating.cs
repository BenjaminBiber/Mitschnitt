namespace Mitschnitt.Core.Storage.Repositories;

/// <summary>Zeile aus <c>item_ratings</c> – Bewertung einer Meldung im Überblick.</summary>
public sealed record ItemRating
{
    /// <summary>Kandidat.</summary>
    public required long CandidateId { get; init; }

    /// <summary>Kanal, in dem bewertet wurde; null nach dessen Löschen.</summary>
    public long? ChannelId { get; init; }

    /// <summary>Titel zum Zeitpunkt der Bewertung.</summary>
    public required string Title { get; init; }

    /// <summary>Wert.</summary>
    public required RatingValue Value { get; init; }

    /// <summary>Grund zu einem Daumen runter oder null.</summary>
    public string? Reason { get; init; }

    /// <summary>JSON der Gewichtsänderungen je Interesse, um sie zurückzunehmen.</summary>
    public string AppliedDelta { get; init; } = "{}";

    /// <summary>Bewertet.</summary>
    public required DateTimeOffset RatedAt { get; init; }
}
