using Mitschnitt.Core.Bridge;
using Mitschnitt.Core.Selection;
using Mitschnitt.Core.Storage.Repositories;
using Mitschnitt.Core.Tips;

namespace Mitschnitt.Core.Overview;

/// <summary>
/// Bewerten und Vormerken im Überblick (spec.md › FR-022). War die Meldung schon in einer Folge, gilt die Bewertung dem
/// Folgenthema, sonst der Meldung; je Meldung gibt es höchstens eine (specs/002-themenkanaele/research.md › K14).
/// </summary>
public sealed class OverviewFeedback(
    CandidateRepository candidates,
    FindingRepository findings,
    EpisodeTopicRepository topics,
    InterestWeighting weighting,
    TipRepository openTips,
    TipService tips,
    TimeProvider? time = null)
{
    private readonly TimeProvider _time = time ?? TimeProvider.System;

    /// <summary>Setzt die Bewertung einer Meldung; null entfernt sie.</summary>
    /// <exception cref="BridgeException"><c>NOT_FOUND</c>, wenn es die Meldung nicht mehr gibt.</exception>
    public void Rate(long candidateId, long? channelId, RatingValue? value, string? reason)
    {
        var candidate = candidates.Get(candidateId) ?? throw Gone();
        var now = _time.GetUtcNow();
        if (topics.ListByCandidate(candidate.Id).LastOrDefault() is { } topic)
        {
            weighting.Rate(topic.Id, value, now, reason);
            return;
        }

        weighting.RateItem(candidate, channelId, FirstFinding(candidateId).Title, value, now, reason);
    }

    /// <summary>Merkt die Meldung als Tipp für die nächste Folge vor.</summary>
    /// <exception cref="BridgeException"><c>CONFLICT</c>, wenn sie schon vorgemerkt ist.</exception>
    public Tip AddTip(long candidateId)
    {
        var url = FirstFinding(candidateId).Url;
        var key = TopicKey.For(url);
        if (openTips.ListOpen().Any(t => TopicKey.For(t.Url) == key))
        {
            throw new BridgeException(BridgeErrorCodes.Conflict, "Diese Meldung ist schon als Tipp vorgemerkt.");
        }

        return tips.Add(url, note: null);
    }

    private Finding FirstFinding(long candidateId) =>
        findings.ListByCandidate(candidateId).OrderBy(f => f.FetchPath == FetchPath.Tip).ThenBy(f => f.FirstSeenAt).ThenBy(f => f.Id).FirstOrDefault()
        ?? throw Gone();

    private static BridgeException Gone() => new(BridgeErrorCodes.NotFound, "Diese Meldung gibt es nicht mehr.");
}
