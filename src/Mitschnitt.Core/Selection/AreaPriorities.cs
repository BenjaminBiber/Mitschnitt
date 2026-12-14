using Mitschnitt.Core.Settings;

namespace Mitschnitt.Core.Selection;

/// <summary>Wirkung der Wichtigkeit eines Themenbereichs auf die Auswahl (research.md › R14).</summary>
public static class AreaPriorities
{
    /// <summary>Wichtigkeit eines Bereichs; ohne Eintrag <see cref="AreaPriority.Normal"/>.</summary>
    public static AreaPriority Of(IReadOnlyDictionary<string, AreaPriority>? priorities, string area) =>
        priorities is not null && priorities.TryGetValue(area, out var priority) ? priority : AreaPriority.Normal;

    /// <summary>Faktor auf <c>score × gewicht</c>: weniger 0,7, normal 1,0, wichtig 1,4.</summary>
    public static double Factor(AreaPriority priority) => priority switch
    {
        AreaPriority.Low => 0.7,
        AreaPriority.High => 1.4,
        _ => 1.0,
    };

    /// <summary>Feste Plätze je Folge: weniger 0, normal 1, wichtig 2.</summary>
    public static int Slots(AreaPriority priority) => priority switch
    {
        AreaPriority.Low => 0,
        AreaPriority.High => 2,
        _ => 1,
    };

    /// <summary>Faktor eines Kandidaten: der höchste seiner Bereiche, ohne Bereich 1,0.</summary>
    public static double FactorOf(IEnumerable<string> areas, IReadOnlyDictionary<string, AreaPriority>? priorities)
    {
        ArgumentNullException.ThrowIfNull(areas);
        var factors = areas.Select(a => Factor(Of(priorities, a))).ToList();
        return factors.Count == 0 ? 1.0 : factors.Max();
    }
}
