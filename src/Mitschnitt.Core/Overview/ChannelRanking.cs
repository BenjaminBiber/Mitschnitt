using Mitschnitt.Core.Channels;
using Mitschnitt.Core.Selection;
using Mitschnitt.Core.Storage.Repositories;

namespace Mitschnitt.Core.Overview;

/// <summary>
/// Ordnet die Meldungen eines Kanals nach <see cref="ChannelRank"/>; Grundlage des Überblicks und der Auswahl für die Folge.
/// Bei gleichem Rang stehen datierte vor undatierten und neuere vor älteren.
/// </summary>
public sealed class ChannelRanking(
    CandidateRepository candidates, FindingRepository findings, ChannelItemRepository items, InterestRepository interests)
{
    private readonly CandidateRepository _candidates = candidates ?? throw new ArgumentNullException(nameof(candidates));
    private readonly FindingRepository _findings = findings ?? throw new ArgumentNullException(nameof(findings));
    private readonly ChannelItemRepository _items = items ?? throw new ArgumentNullException(nameof(items));
    private readonly InterestRepository _interests = interests ?? throw new ArgumentNullException(nameof(interests));

    /// <summary>Alle Meldungen über der Schwelle und im Aktualitätsfenster von <paramref name="channel"/>, beste zuerst.</summary>
    public IReadOnlyList<RankedItem> For(Channel channel, ChannelScope scope)
    {
        ArgumentNullException.ThrowIfNull(channel);
        ArgumentNullException.ThrowIfNull(scope);
        var keywords = _interests.ListByChannel(channel.Id);
        var weights = keywords.Where(i => i.Selected).ToDictionary(i => i.Id, i => i.Weight);
        var deselected = keywords.Where(i => !i.Selected).Select(i => i.Id).ToHashSet();
        var result = new List<RankedItem>();
        foreach (var item in _items.ListFresh(channel.Id, scope.MinScore(channel), scope.FreshSince(channel)))
        {
            if (_candidates.Get(item.CandidateId) is not { } candidate || candidate.Status == CandidateStatus.Rejected)
            {
                continue;
            }

            var usable = _findings.ListByCandidate(candidate.Id).Where(f => !scope.IsBlocked(f))
                .OrderBy(f => f.FetchPath == FetchPath.Tip).ThenBy(f => f.FirstSeenAt).ThenBy(f => f.Id).ToList();
            if (!usable.Any(f => scope.BelongsTo(f, channel) && scope.IsFresh(f, channel)))
            {
                continue;
            }

            var assignment = InterestWeights.InterestOf(item.InterestIds, weights, deselected);
            var providers = usable.Select(f => ProviderKey.For(f.Url)).Distinct(StringComparer.Ordinal).Count();
            result.Add(new RankedItem
            {
                Channel = channel,
                Candidate = candidate,
                Item = item,
                Findings = usable,
                Assignment = assignment,
                Providers = providers,
                Rank = ChannelRank.Of(item.Score, assignment.Weight, providers),
                PublishedAt = usable.Select(f => f.PublishedAt).FirstOrDefault(p => p is not null),
                FirstSeenAt = usable.Min(f => f.FirstSeenAt),
            });
        }

        return
        [
            .. result.OrderByDescending(r => r.Rank).ThenByDescending(r => r.PublishedAt is not null)
                .ThenByDescending(r => r.PublishedAt ?? r.FirstSeenAt).ThenByDescending(r => r.Candidate.Id),
        ];
    }
}
