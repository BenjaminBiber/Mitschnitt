using Mitschnitt.Core.Channels;
using Mitschnitt.Core.Pipeline;
using Mitschnitt.Core.Scheduling;
using Mitschnitt.Core.Selection;
using Mitschnitt.Core.Settings;
using Mitschnitt.Core.Storage.Repositories;

namespace Mitschnitt.Core.Overview;

/// <summary>Stellt den Überblick je Kanal und seinen Stand zusammen (spec.md › FR-015, FR-021). Ruft das Sprachmodell nie auf.</summary>
public sealed class OverviewReader(
    ChannelCatalog channels,
    ChannelScopeFactory scopes,
    ChannelRanking ranking,
    CandidateRepository candidates,
    FindingRepository findings,
    SourceRepository sources,
    EpisodeRepository episodes,
    EpisodeTopicRepository topics,
    RatingRepository ratings,
    ItemRatingRepository itemRatings,
    TipRepository tips,
    RunRepository runs,
    RunStepRepository steps,
    SettingsStore settings,
    OverviewSchedule schedule)
{
    /// <summary>Alle Kanäle mit ihren Meldungen.</summary>
    public OverviewData Get()
    {
        var current = settings.Load();
        var scope = scopes.Create();
        var active = scope.Active.ToDictionary(c => c.Id);
        var labels = sources.List().ToDictionary(s => s.Id, s => s.Label);
        var tipped = tips.ListOpen().Select(t => TopicKey.For(t.Url)).ToHashSet(StringComparer.Ordinal);
        var result = new List<OverviewChannel>();
        foreach (var view in channels.List())
        {
            var ranked = active.TryGetValue(view.Id, out var channel) ? ranking.For(channel, scope) : [];
            result.Add(new OverviewChannel
            {
                Id = view.Id,
                Name = view.Name,
                Active = view.Active,
                Unsupplied = view.Unsupplied,
                Total = ranked.Count,
                Items = [.. ranked.Take(view.MaxOverviewItems ?? current.Overview.MaxItems).Select(r => ToItem(r, labels, tipped))],
            });
        }

        return new OverviewData(current.Overview.Enabled, steps.LastMergedAt(), schedule.Next(current), Pending(scope), result);
    }

    /// <summary>Stand ohne Meldungen.</summary>
    public OverviewStatus Status(AppSettings current)
    {
        ArgumentNullException.ThrowIfNull(current);
        var last = runs.GetLatest(RunKind.Overview);
        return new OverviewStatus
        {
            Enabled = current.Overview.Enabled,
            UpdatedAt = steps.LastMergedAt(),
            NextRunAt = schedule.Next(current),
            Pending = Pending(scopes.Create()),
            LastRun = last is null ? null : LastRunInfo.From(last, episodeId: null),
        };
    }

    /// <summary>Frische Meldungen, die für mindestens einen aktiven Kanal in Frage kommen und noch nicht eingeordnet sind.</summary>
    private int Pending(ChannelScope scope) =>
        candidates.ListFresh(CandidateStatus.New, scope.EarliestFresh).Count(c => scope.Allowed(findings.ListByCandidate(c.Id)).Count > 0);

    private OverviewItem ToItem(RankedItem ranked, Dictionary<long, string?> labels, HashSet<string> tipped)
    {
        var candidate = ranked.Candidate;
        var first = ranked.Findings[0];
        var topic = topics.ListByCandidate(candidate.Id).LastOrDefault();
        var episode = topic is null ? null : episodes.Get(topic.EpisodeId);
        var topicRating = topic is null ? null : ratings.GetByEpisodeTopic(topic.Id);
        var itemRating = topic is null ? itemRatings.Get(candidate.Id) : null;
        var rating = topicRating?.Value ?? itemRating?.Value;
        return new OverviewItem
        {
            CandidateId = candidate.Id,
            Title = first.Title,
            Sentence = candidate.Sentence,
            Url = first.Url,
            Date = ranked.PublishedAt ?? ranked.FirstSeenAt,
            Dated = ranked.PublishedAt is not null,
            Sources =
            [
                .. ranked.Findings.Where(f => f.FetchPath != FetchPath.Tip || ranked.Findings.Count == 1)
                    .Select(f => new OverviewSource(Label(f, labels), f.Url)).DistinctBy(s => s.Label, StringComparer.OrdinalIgnoreCase),
            ],
            ProviderCount = ranked.Providers,
            IsUpdate = candidate.UpdateOfCandidateId is not null,
            EpisodeId = episode?.Id,
            EpisodeTitle = episode?.Title,
            Rating = rating is { } value ? DbValue.FromEnum(value) : null,
            RatingReason = topicRating?.Reason ?? itemRating?.Reason,
            Tipped = tipped.Contains(TopicKey.For(first.Url)),
        };
    }

    private static string Label(Finding finding, Dictionary<long, string?> labels)
    {
        if (finding.SourceId is { } id && labels.GetValueOrDefault(id) is { Length: > 0 } label)
        {
            return label;
        }

        return Uri.TryCreate(finding.Url, UriKind.Absolute, out var uri) && uri.Host.Length > 0
            ? uri.Host.StartsWith("www.", StringComparison.OrdinalIgnoreCase) ? uri.Host[4..] : uri.Host
            : "Quelle";
    }
}
