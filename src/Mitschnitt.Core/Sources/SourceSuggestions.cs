using Mitschnitt.Core.Interests;
using Mitschnitt.Core.Storage.Repositories;

namespace Mitschnitt.Core.Sources;

/// <summary>
/// Quellenvorschläge aus dem Themenkatalog (<see cref="SourceCatalogData"/>) für die gewählten Themen: Einträge der gewählten
/// Kacheln und die allgemeinen Einträge jedes Bereichs, in dem mindestens ein Thema gewählt ist (auch ein eigenes mit
/// Bereich). Dieselbe Quelle aus zwei Bereichen erscheint einmal. Kachel-Treffer stehen vor allgemeinen Quellen, freie vor
/// kostenpflichtigen. Jeder Vorschlag trägt <see cref="SourceSuggestion.Exists"/>; der Filter (Sperrliste) wirkt vorher.
/// </summary>
public sealed class SourceSuggestions(
    SourceRepository sources,
    InterestRepository interests,
    ISourceSuggestionFilter? filter = null,
    SourceCatalogData? catalog = null)
{
    private readonly SourceRepository _sources = sources ?? throw new ArgumentNullException(nameof(sources));
    private readonly InterestRepository _interests = interests ?? throw new ArgumentNullException(nameof(interests));
    private readonly ISourceSuggestionFilter _filter = filter ?? AllowAllSourceSuggestions.Instance;
    private readonly SourceCatalogData _catalog = catalog ?? SourceCatalogData.Default;

    /// <summary>Vorschläge für die gewählten Themen, auf Wunsch nur für einen Bereich.</summary>
    public IReadOnlyList<SourceSuggestion> List(string? areaKey = null) =>
        Select(_catalog, _interests.ListSelected(), _sources.List(), _filter, areaKey);

    /// <summary>Wie viele Vorschläge ein Bereich für die gewählten Themen hat und wie viele davon noch fehlen.</summary>
    public (int Total, int Missing) AreaState(TopicArea area)
    {
        ArgumentNullException.ThrowIfNull(area);
        var list = List(area.Key);
        return (list.Count, list.Count(s => !s.Exists));
    }

    /// <summary>Kern der Auswahl, ohne Datenbank.</summary>
    public static IReadOnlyList<SourceSuggestion> Select(
        SourceCatalogData catalog,
        IEnumerable<Interest> interests,
        IEnumerable<Source> existing,
        ISourceSuggestionFilter? filter = null,
        string? areaKey = null)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(interests);
        ArgumentNullException.ThrowIfNull(existing);
        filter ??= AllowAllSourceSuggestions.Instance;

        var selected = interests.Where(i => i.Selected).ToList();
        var have = existing.Select(SourceKey.Of).ToHashSet();
        var only = areaKey is null ? null : TopicAreas.Find(areaKey);
        if (areaKey is not null && only is null)
        {
            return [];
        }

        var picked = new List<(CatalogEntry Entry, List<string> Tiles)>();
        var byKey = new Dictionary<(SourceType, string), int>();
        foreach (var area in TopicAreas.All.Where(a => only is null || a == only))
        {
            var inArea = selected.Where(i => TopicAreas.Find(i.Area) == area).ToList();
            if (inArea.Count == 0)
            {
                continue;
            }

            var tiles = inArea.Where(i => i.Predefined).Select(i => i.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
            foreach (var entry in catalog.ForArea(area.Key))
            {
                var matched = entry.Tiles.Where(tiles.Contains).ToList();
                if (!entry.IsGeneral && matched.Count == 0)
                {
                    continue;
                }

                var key = SourceKey.Of(entry.Type, entry.Value);
                if (!filter.Allows(key.Type, key.Value))
                {
                    continue;
                }

                if (byKey.TryGetValue(key, out var index))
                {
                    picked[index].Tiles.AddRange(matched.Where(t => !picked[index].Tiles.Contains(t)));
                    continue;
                }

                byKey[key] = picked.Count;
                picked.Add((entry, matched));
            }
        }

        return
        [
            .. picked
                .OrderBy(p => p.Tiles.Count == 0 ? 1 : 0)
                .ThenBy(p => p.Entry.Access)
                .Select(p => new SourceSuggestion
                {
                    Type = DbValue.FromEnum(p.Entry.Type),
                    Value = p.Entry.Value,
                    Label = p.Entry.Label,
                    Area = p.Entry.Area,
                    Tiles = p.Tiles,
                    Access = AccessText(p.Entry.Access),
                    Reason = p.Entry.Reason,
                    Checked = p.Entry.Checked,
                    IsShowcaseSource = p.Entry.Showcase,
                    Exists = have.Contains(SourceKey.Of(p.Entry.Type, p.Entry.Value)),
                }),
        ];
    }

    /// <summary>Zugang als Text für die Bridge.</summary>
    public static string AccessText(SourceAccess access) => access switch
    {
        SourceAccess.Partial => "partial",
        SourceAccess.Paid => "paid",
        _ => "free",
    };
}
