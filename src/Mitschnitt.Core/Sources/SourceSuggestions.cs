using Mitschnitt.Core.Interests;
using Mitschnitt.Core.Storage.Repositories;

namespace Mitschnitt.Core.Sources;

/// <summary>
/// Quellenvorschläge aus dem Themenkatalog (<see cref="SourceCatalogData"/>) für die gewählten Themen: Einträge der gewählten
/// Kacheln und die allgemeinen Einträge jeder Vorlage, deren Kanal mindestens ein gewähltes Thema hat (auch ein eigenes).
/// Kanäle ohne Vorlage haben keine Vorschläge aus dem Katalog. Pausierte Kanäle zählen in der Gesamtliste nur, solange
/// keiner aktiv ist (Ersteinrichtung). Dieselbe Quelle aus zwei Kanälen erscheint einmal und nennt
/// beide. Kachel-Treffer stehen vor allgemeinen Quellen, freie vor kostenpflichtigen. Jeder Vorschlag trägt <see cref="SourceSuggestion.Exists"/>; der Filter (Sperrliste) wirkt vorher.
/// </summary>
public sealed class SourceSuggestions(
    SourceRepository sources,
    InterestRepository interests,
    ChannelRepository channels,
    ISourceSuggestionFilter? filter = null,
    SourceCatalogData? catalog = null)
{
    private readonly SourceRepository _sources = sources ?? throw new ArgumentNullException(nameof(sources));
    private readonly InterestRepository _interests = interests ?? throw new ArgumentNullException(nameof(interests));
    private readonly ChannelRepository _channels = channels ?? throw new ArgumentNullException(nameof(channels));
    private readonly ISourceSuggestionFilter _filter = filter ?? AllowAllSourceSuggestions.Instance;
    private readonly SourceCatalogData _catalog = catalog ?? SourceCatalogData.Default;

    /// <summary>Vorschläge für die gewählten Themen, auf Wunsch nur für einen Kanal.</summary>
    public IReadOnlyList<SourceSuggestion> List(long? channelId = null) =>
        Select(_catalog, _channels.List(), _interests.ListSelected(), _sources.List(), _filter, channelId);

    /// <summary>Wie viele Vorschläge ein Kanal für die gewählten Themen hat und wie viele davon noch fehlen.</summary>
    public (int Total, int Missing) ChannelState(long channelId)
    {
        var list = List(channelId);
        return (list.Count, list.Count(s => !s.Exists));
    }

    /// <summary>Kern der Auswahl, ohne Datenbank.</summary>
    public static IReadOnlyList<SourceSuggestion> Select(
        SourceCatalogData catalog,
        IEnumerable<Channel> channels,
        IEnumerable<Interest> interests,
        IEnumerable<Source> existing,
        ISourceSuggestionFilter? filter = null,
        long? channelId = null)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(channels);
        ArgumentNullException.ThrowIfNull(interests);
        ArgumentNullException.ThrowIfNull(existing);
        filter ??= AllowAllSourceSuggestions.Instance;

        var selected = interests.Where(i => i.Selected).ToList();
        var have = existing.Select(SourceKey.Of).ToHashSet();
        var all = channels.ToList();
        var wanted = channelId is { } only ? all.Where(c => c.Id == only)
            : all.Any(c => c.Active) ? all.Where(c => c.Active)
            : all;

        var picked = new List<(CatalogEntry Entry, List<long> Channels, List<string> Tiles)>();
        var byKey = new Dictionary<(SourceType, string), int>();
        foreach (var channel in wanted)
        {
            var inChannel = selected.Where(i => i.ChannelId == channel.Id).ToList();
            if (channel.TemplateKey is null || inChannel.Count == 0)
            {
                continue;
            }

            var tiles = inChannel.Where(i => i.Predefined).Select(i => i.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
            foreach (var entry in catalog.ForArea(channel.TemplateKey))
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
                    picked[index].Channels.Add(channel.Id);
                    picked[index].Tiles.AddRange(matched.Where(t => !picked[index].Tiles.Contains(t)));
                    continue;
                }

                byKey[key] = picked.Count;
                picked.Add((entry, [channel.Id], matched));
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
                    ChannelIds = p.Channels,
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
