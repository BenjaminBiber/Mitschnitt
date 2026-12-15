using Mitschnitt.Core.Storage.Repositories;

namespace Mitschnitt.Core.Selection;

/// <summary>
/// Bündelt Fundstücke eines Laufs über ihren <see cref="TopicKey"/> zu Kandidaten. Offene Kandidaten nehmen neue
/// Fundstücke auf und behalten ihren Zustand, denn jede Meldung wird nur einmal eingeordnet; ein verworfener wird wieder
/// <c>NEW</c>, bei einer Dublette geht das Fundstück an ihr Original. Zu einem behandelten Kandidaten (<c>COVERED</c>)
/// entsteht ein Update-Kandidat <c>key#u&lt;runId&gt;</c>, sofern noch keiner offen ist, mit Verweis
/// <c>update_of_candidate_id</c> (data-model.md › Kandidat).
/// </summary>
public sealed class CandidateMerger(CandidateRepository candidates, FindingRepository findings)
{
    private readonly CandidateRepository _candidates = candidates;
    private readonly FindingRepository _findings = findings;

    /// <summary>Ordnet die noch nicht zugeordneten <paramref name="items"/> Kandidaten zu.</summary>
    /// <returns>IDs der berührten Kandidaten in der Reihenfolge ihres ersten Auftretens.</returns>
    public IReadOnlyList<long> Merge(long runId, IEnumerable<Finding> items)
    {
        var touched = new List<long>();
        foreach (var finding in items.Where(f => f.CandidateId is null).OrderBy(f => f.Id))
        {
            var origin = finding.FetchPath == FetchPath.Tip ? CandidateOrigin.Tip : CandidateOrigin.Auto;
            var candidateId = CandidateFor(runId, TopicKey.For(finding.Url, finding.Text), origin);
            _findings.AssignCandidate(finding.Id, candidateId);
            if (!touched.Contains(candidateId))
            {
                touched.Add(candidateId);
            }
        }

        return touched;
    }

    private long CandidateFor(long runId, string key, CandidateOrigin origin)
    {
        var candidate = Original(_candidates.GetByTopicKey(key));
        if (candidate?.Status == CandidateStatus.Covered)
        {
            var coveredId = candidate.Id;
            var coveredKey = candidate.TopicKey;
            key = $"{coveredKey}#u{runId}";
            candidate = _candidates.GetOpenUpdate(coveredKey) ?? _candidates.GetByTopicKey(key);
            if (candidate is null)
            {
                return Create(runId, key, origin, coveredId);
            }
        }

        if (candidate is null)
        {
            return Create(runId, key, origin, null);
        }

        if (candidate.Status == CandidateStatus.Rejected)
        {
            _candidates.SetStatus(candidate.Id, CandidateStatus.New);
        }

        if (origin == CandidateOrigin.Tip && candidate.Origin != CandidateOrigin.Tip)
        {
            _candidates.SetOrigin(candidate.Id, CandidateOrigin.Tip);
        }

        return candidate.Id;
    }

    private Candidate? Original(Candidate? candidate)
    {
        // Jede Dublette verweist auf ein älteres oder im selben Paket gewähltes Original; die Grenze schützt nur vor Kreisen.
        for (var hops = 0; hops < 10 && candidate?.DuplicateOfCandidateId is { } original; hops++)
        {
            candidate = _candidates.Get(original);
        }

        return candidate;
    }

    private long Create(long runId, string key, CandidateOrigin origin, long? updateOf) => _candidates.Add(new Candidate
    {
        TopicKey = key,
        RunId = runId,
        Kind = CandidateKind.Other,
        Origin = origin,
        UpdateOfCandidateId = updateOf,
    });
}
