namespace Mitschnitt.Core.Storage.Repositories;

/// <summary>Zeile aus <c>ratings</c> – Bewertung eines Themenbeitrags (die letzte gilt).</summary>
public sealed record Rating
{
    /// <summary>Höchstlänge von <see cref="Reason"/>.</summary>
    public const int MaxReasonLength = 300;

    /// <summary>ID; 0 vor dem Einfügen.</summary>
    public long Id { get; init; }

    /// <summary>Bewerteter Themenbeitrag.</summary>
    public required long EpisodeTopicId { get; init; }

    /// <summary>Wert.</summary>
    public required RatingValue Value { get; init; }

    /// <summary>Grund des Hörers zu einem Daumen runter (höchstens <see cref="MaxReasonLength"/> Zeichen) oder null.</summary>
    public string? Reason { get; init; }

    /// <summary>JSON der Gewichtsänderungen je Interesse, um sie zurückzunehmen.</summary>
    public string AppliedDelta { get; init; } = "{}";

    /// <summary>Bewertet.</summary>
    public required DateTimeOffset RatedAt { get; init; }
}
