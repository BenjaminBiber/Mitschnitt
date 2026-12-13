using Mitschnitt.Core.Storage.Repositories;

namespace Mitschnitt.Core.Selection;

/// <summary>Gewichte der Interessenthemen nach research.md › R14.</summary>
public static class InterestWeights
{
    /// <summary>Untere Grenze.</summary>
    public const double Min = 0.2;

    /// <summary>Obere Grenze.</summary>
    public const double Max = 2.0;

    /// <summary>Startgewicht und Gewicht eines Kandidaten ohne Thema.</summary>
    public const double Start = 1.0;

    /// <summary>Gewicht eines Kandidaten, der nur abgewählten Themen zugeordnet ist.</summary>
    public const double Deselected = 0.5;

    /// <summary>
    /// Neues Gewicht nach geänderter Bewertung: die Wirkung der alten Bewertung wird zurückgenommen, die der neuen
    /// angewandt (hoch +0,1, runter −0,15); begrenzt auf 0,2–2,0, gerundet auf zwei Nachkommastellen.
    /// </summary>
    public static double ApplyFeedback(double weight, RatingValue? previous, RatingValue? next)
    {
        var raw = weight - Effect(previous) + Effect(next);
        return Math.Round(Math.Clamp(raw, Min, Max), 2, MidpointRounding.AwayFromZero);
    }

    /// <summary>
    /// Gewicht und Hauptthema: das gewählte zugeordnete Thema mit dem höchsten Gewicht, bei Gleichstand die kleinere
    /// ID. Ohne gewählte, aber mit abgewählten Themen 0,5 und die kleinste abgewählte ID; ganz ohne Thema 1,0.
    /// </summary>
    /// <param name="interestIds">Zugeordnete Interessen-IDs des Kandidaten.</param>
    /// <param name="selectedWeights">Gewichte der gewählten Themen.</param>
    /// <param name="deselected">IDs der abgewählten Themen.</param>
    public static InterestAssignment InterestOf(
        IEnumerable<long> interestIds,
        IReadOnlyDictionary<long, double> selectedWeights,
        IReadOnlySet<long> deselected)
    {
        double bestWeight = Start;
        long? bestId = null;
        long? firstDeselected = null;
        foreach (var id in interestIds)
        {
            if (deselected.Contains(id) && (firstDeselected is null || id < firstDeselected))
            {
                firstDeselected = id;
            }

            if (!selectedWeights.TryGetValue(id, out var weight))
            {
                continue;
            }

            if (bestId is null || weight > bestWeight || (weight == bestWeight && id < bestId))
            {
                bestWeight = weight;
                bestId = id;
            }
        }

        if (bestId is null && firstDeselected is not null)
        {
            return new InterestAssignment(Deselected, firstDeselected);
        }

        return new InterestAssignment(bestWeight, bestId);
    }

    private static double Effect(RatingValue? rating) => rating switch
    {
        RatingValue.Up => 0.1,
        RatingValue.Down => -0.15,
        _ => 0,
    };
}
