using Mitschnitt.Core.Storage.Repositories;

namespace Mitschnitt.Core.Selection;

/// <summary>Auswahl der Themen einer Folge nach research.md › R14.</summary>
public static class Ranker
{
    /// <summary>Mindestlänge der Folge je Thema in Zeichen.</summary>
    public const int MinCharsPerTopic = 600;

    /// <summary>Höchstzahl der Themen je Hauptthema, solange es Alternativen gibt.</summary>
    public const int MaxPerMainTopic = 2;

    /// <summary>Anzahl der Plätze: <c>min(maxTopics, floor(podcastChars / 600))</c>, mindestens 0.</summary>
    public static int Limit(int maxTopics, int podcastChars) =>
        Math.Max(0, Math.Min(maxTopics, podcastChars / MinCharsPerTopic));

    /// <summary>
    /// Tipps zuerst (nach Eingang), dann bis zu <paramref name="showcaseSlots"/> Showcases, dann je Themenbereich seine
    /// festen Plätze (<paramref name="areaSlots"/>, ohne Angabe einer) mit seinen besten Kandidaten, dann die übrigen nach
    /// <c>score × gewicht</c> ab <paramref name="minScore"/>; höchstens zwei je Hauptthema, solange andere bleiben.
    /// </summary>
    public static IReadOnlyList<SelectedTopic> Select(
        IEnumerable<SelectableCandidate> candidates, int maxTopics, int minScore, int podcastChars, int showcaseSlots,
        Func<string, int>? areaSlots = null)
    {
        var slotsOf = areaSlots ?? (_ => 1);
        var all = candidates.ToList();
        var limit = Limit(maxTopics, podcastChars);

        var tips = all.Where(c => c.Origin == CandidateOrigin.Tip).OrderBy(c => c.FirstSeenAt).ToList();
        var autos = all
            .Where(c => c.Origin == CandidateOrigin.Auto && c.Score >= minScore)
            .OrderByDescending(c => c.Score * c.Weight)
            .ThenBy(c => c.FirstSeenAt)
            .ToList();

        // Tipps werden zuletzt gestrichen: sie belegen die Plätze zuerst.
        var picked = tips.Take(limit).ToList();
        var perMain = new Dictionary<long, int>();
        var perArea = new Dictionary<string, int>(StringComparer.Ordinal);
        void Count(SelectableCandidate c)
        {
            if (c.MainTopicId is { } main)
            {
                perMain[main] = perMain.GetValueOrDefault(main) + 1;
            }

            foreach (var area in c.Areas)
            {
                perArea[area] = perArea.GetValueOrDefault(area) + 1;
            }
        }

        bool MainFull(SelectableCandidate c) =>
            c.MainTopicId is { } main && perMain.GetValueOrDefault(main) >= MaxPerMainTopic;

        picked.ForEach(Count);

        var chosen = new HashSet<long>();
        foreach (var c in ShowcaseSlots.Pick(autos, showcaseSlots, limit - picked.Count))
        {
            chosen.Add(c.Id);
            Count(c);
        }

        // Feste Plätze je Themenbereich: sonst verdrängt ein Bereich mit vielen gewählten Themen die anderen ganz.
        // In Rangfolge, damit bei zu wenigen Plätzen der Bereich mit dem stärksten Kandidaten zum Zug kommt.
        foreach (var c in autos)
        {
            if (picked.Count + chosen.Count >= limit)
            {
                break;
            }

            if (!chosen.Contains(c.Id) && !MainFull(c) && c.Areas.Any(a => perArea.GetValueOrDefault(a) < slotsOf(a)))
            {
                chosen.Add(c.Id);
                Count(c);
            }
        }

        var deferred = new List<SelectableCandidate>();
        foreach (var c in autos)
        {
            if (picked.Count + chosen.Count >= limit)
            {
                break;
            }

            if (chosen.Contains(c.Id))
            {
                continue;
            }

            if (MainFull(c))
            {
                deferred.Add(c);
                continue;
            }

            chosen.Add(c.Id);
            Count(c);
        }

        // Keine Alternativen mehr: mit zurückgestellten Kandidaten auffüllen.
        foreach (var c in deferred)
        {
            if (picked.Count + chosen.Count >= limit)
            {
                break;
            }

            chosen.Add(c.Id);
        }

        return picked
            .Concat(autos.Where(c => chosen.Contains(c.Id)))
            .Select((c, i) => new SelectedTopic(c.Id, i == 0, i + 1))
            .ToList();
    }
}
