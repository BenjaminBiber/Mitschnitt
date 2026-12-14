using Mitschnitt.Core.Storage.Repositories;

namespace Mitschnitt.Core.Selection;

/// <summary>Kandidat, wie ihn der <see cref="Ranker"/> braucht.</summary>
public sealed record SelectableCandidate
{
    /// <summary>ID des Kandidaten.</summary>
    public required long Id { get; init; }

    /// <summary>Herkunft; Tipps belegen die Plätze zuerst.</summary>
    public required CandidateOrigin Origin { get; init; }

    /// <summary>Punktzahl 0–100 aus dem Vorsortieren.</summary>
    public required int Score { get; init; }

    /// <summary>Gewicht nach <see cref="InterestWeights.InterestOf"/>.</summary>
    public double Weight { get; init; } = InterestWeights.Start;

    /// <summary>Hauptthema (Interessen-ID) oder <c>null</c> ohne Thema.</summary>
    public long? MainTopicId { get; init; }

    /// <summary>Zeitpunkt der ersten Sichtung; entscheidet bei Gleichstand.</summary>
    public required DateTimeOffset FirstSeenAt { get; init; }

    /// <summary>Art; <see cref="CandidateKind.Showcase"/> bekommt feste Plätze.</summary>
    public CandidateKind? Kind { get; init; }

    /// <summary>
    /// Themenbereiche (<c>TopicAreas</c>-Schlüssel) der gewählten zugeordneten Themen; jeder Bereich mit einem Kandidaten
    /// ab <c>minScore</c> bekommt einen Platz.
    /// </summary>
    public IReadOnlyCollection<string> Areas { get; init; } = [];
}
