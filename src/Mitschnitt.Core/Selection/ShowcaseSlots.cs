using Mitschnitt.Core.Storage.Repositories;

namespace Mitschnitt.Core.Selection;

/// <summary>Feste Plätze für Showcases nach research.md › R14; ohne Grenze je Hauptthema.</summary>
public static class ShowcaseSlots
{
    /// <summary>
    /// Die besten Showcases aus <paramref name="ranked"/> (bereits nach Rang sortiert), höchstens
    /// <paramref name="slots"/> und höchstens <paramref name="free"/> Stück.
    /// </summary>
    public static IReadOnlyList<SelectableCandidate> Pick(IEnumerable<SelectableCandidate> ranked, int slots, int free) =>
        ranked.Where(c => c.Kind == CandidateKind.Showcase).Take(Math.Max(0, Math.Min(slots, free))).ToList();
}
