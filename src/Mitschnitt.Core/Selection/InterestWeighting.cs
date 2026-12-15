using System.Globalization;
using System.Text.Json;
using Mitschnitt.Core.Storage.Repositories;

namespace Mitschnitt.Core.Selection;

/// <summary>
/// Wendet Bewertungen auf die Gewichte der Interessenthemen an: hoch +0,1, runter −0,15 auf alle dem Kandidaten
/// zugeordneten Themen, begrenzt auf 0,2–2,0. Ein Daumen runter mit Grund ändert kein Gewicht: der Grund sagt genauer,
/// was nicht gefiel, und wirkt über das Vorsortieren. Die tatsächlich angewandte Änderung je Thema steht in
/// <c>ratings.applied_delta</c> und wird bei einer geänderten oder entfernten Bewertung zurückgenommen.
/// </summary>
public sealed class InterestWeighting(
    RatingRepository ratings,
    EpisodeTopicRepository topics,
    CandidateRepository candidates,
    InterestRepository interests,
    ItemRatingRepository? itemRatings = null,
    ChannelItemRepository? channelItems = null)
{
    private readonly RatingRepository _ratings = ratings ?? throw new ArgumentNullException(nameof(ratings));
    private readonly EpisodeTopicRepository _topics = topics ?? throw new ArgumentNullException(nameof(topics));
    private readonly CandidateRepository _candidates = candidates ?? throw new ArgumentNullException(nameof(candidates));
    private readonly InterestRepository _interests = interests ?? throw new ArgumentNullException(nameof(interests));

    /// <summary>
    /// Setzt die Bewertung eines Themenbeitrags (null entfernt sie) und passt die Gewichte an; die letzte Bewertung
    /// gilt. <paramref name="reason"/> wird nur zu runter gespeichert. Gibt false zurück, wenn der Themenbeitrag nicht
    /// existiert.
    /// </summary>
    public bool Rate(long episodeTopicId, RatingValue? value, DateTimeOffset ratedAt, string? reason = null)
    {
        var topic = _topics.Get(episodeTopicId);
        if (topic is null)
        {
            return false;
        }

        var previous = _ratings.GetByEpisodeTopic(episodeTopicId);
        if (previous is not null)
        {
            Revert(ParseDelta(previous.AppliedDelta));
        }

        // Je Meldung zählt eine Bewertung: Die des Folgenthemas löst eine frühere aus dem Überblick ab.
        if (topic.CandidateId is { } rated)
        {
            RemoveItemRating(rated);
        }

        if (value is null)
        {
            _ratings.DeleteByEpisodeTopic(episodeTopicId);
            return true;
        }

        var kept = KeptReason(value.Value, reason);
        var applied = kept is null ? Apply(InterestIdsOf(topic), value.Value) : [];
        _ratings.Upsert(new Rating
        {
            EpisodeTopicId = episodeTopicId, Value = value.Value, Reason = kept, AppliedDelta = FormatDelta(applied), RatedAt = ratedAt,
        });
        return true;
    }

    /// <summary>
    /// Setzt die Bewertung einer Meldung im Überblick (null entfernt sie). Sie wirkt wie die eines Folgenthemas, aber nur auf
    /// die Stichworte des Kanals, in dem bewertet wurde.
    /// </summary>
    public void RateItem(Candidate candidate, long? channelId, string title, RatingValue? value, DateTimeOffset ratedAt, string? reason = null)
    {
        ArgumentNullException.ThrowIfNull(candidate);
        var store = itemRatings ?? throw new InvalidOperationException("Bewertungen im Überblick sind nicht eingerichtet.");
        RemoveItemRating(candidate.Id);
        if (value is null)
        {
            return;
        }

        var kept = KeptReason(value.Value, reason);
        var inChannel = channelItems?.ListByCandidate(candidate.Id).FirstOrDefault(i => i.ChannelId == channelId);
        var applied = kept is null ? Apply(inChannel?.InterestIds ?? IdList.Parse(candidate.InterestIds), value.Value) : [];
        store.Upsert(new ItemRating
        {
            CandidateId = candidate.Id, ChannelId = inChannel?.ChannelId, Title = title, Value = value.Value, Reason = kept,
            AppliedDelta = FormatDelta(applied), RatedAt = ratedAt,
        });
    }

    /// <summary>Liest <c>applied_delta</c> (<c>{"interestId": delta}</c>); unlesbare Werte ergeben eine leere Zuordnung.</summary>
    public static IReadOnlyDictionary<long, double> ParseDelta(string json)
    {
        try
        {
            var raw = JsonSerializer.Deserialize<Dictionary<string, double>>(json) ?? [];
            var result = new Dictionary<long, double>();
            foreach (var (key, delta) in raw)
            {
                if (long.TryParse(key, NumberStyles.Integer, CultureInfo.InvariantCulture, out var id))
                {
                    result[id] = delta;
                }
            }

            return result;
        }
        catch (JsonException)
        {
            return new Dictionary<long, double>();
        }
    }

    /// <summary>Schreibt <c>applied_delta</c>, Schlüssel aufsteigend.</summary>
    public static string FormatDelta(IReadOnlyDictionary<long, double> delta) =>
        JsonSerializer.Serialize(delta.OrderBy(d => d.Key).ToDictionary(d => d.Key.ToString(CultureInfo.InvariantCulture), d => d.Value));

    private static string? KeptReason(RatingValue value, string? reason) =>
        value == RatingValue.Down && !string.IsNullOrWhiteSpace(reason) ? reason.Trim() : null;

    private void RemoveItemRating(long candidateId)
    {
        if (itemRatings?.Get(candidateId) is { } previous)
        {
            Revert(ParseDelta(previous.AppliedDelta));
            itemRatings.Delete(candidateId);
        }
    }

    private Dictionary<long, double> Apply(IEnumerable<long> interestIds, RatingValue value)
    {
        var applied = new Dictionary<long, double>();
        foreach (var id in interestIds.Distinct())
        {
            var interest = _interests.Get(id);
            if (interest is null)
            {
                continue;
            }

            var weight = InterestWeights.ApplyFeedback(interest.Weight, null, value);
            applied[id] = Math.Round(weight - interest.Weight, 2, MidpointRounding.AwayFromZero);
            _interests.SetWeight(id, weight);
        }

        return applied;
    }

    private void Revert(IReadOnlyDictionary<long, double> delta)
    {
        foreach (var (id, change) in delta)
        {
            var interest = _interests.Get(id);
            if (interest is null)
            {
                continue;
            }

            var weight = Math.Round(Math.Clamp(interest.Weight - change, InterestWeights.Min, InterestWeights.Max), 2, MidpointRounding.AwayFromZero);
            _interests.SetWeight(id, weight);
        }
    }

    private IEnumerable<long> InterestIdsOf(EpisodeTopic topic)
    {
        if (topic.CandidateId is not { } candidateId || _candidates.Get(candidateId) is not { } candidate)
        {
            return [];
        }

        try
        {
            return JsonSerializer.Deserialize<long[]>(candidate.InterestIds) ?? [];
        }
        catch (JsonException)
        {
            return [];
        }
    }
}
