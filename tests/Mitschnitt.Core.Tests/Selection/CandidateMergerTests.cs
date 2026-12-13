using Mitschnitt.Core.Selection;
using Mitschnitt.Core.Storage.Repositories;
using Mitschnitt.Core.Tests.Storage;

namespace Mitschnitt.Core.Tests.Selection;

public sealed class CandidateMergerTests : TempDatabase
{
    private readonly CandidateRepository _candidates;
    private readonly FindingRepository _findings;
    private readonly CandidateMerger _merger;
    private readonly long _sourceId;

    public CandidateMergerTests()
    {
        _candidates = new CandidateRepository(Database);
        _findings = new FindingRepository(Database);
        _merger = new CandidateMerger(_candidates, _findings);
        _sourceId = new SourceRepository(Database).Add(new Source { Type = SourceType.Feed, Value = "https://x/feed" });
    }

    [Fact]
    public void Buendelt_Fundstuecke_mit_gleichem_Schluessel()
    {
        var run = NewRun();
        var a = Add("a", "https://github.com/foo/bar");
        var b = Add("b", "https://x.com/p/1", "siehe https://github.com/Foo/Bar");
        var c = Add("c", "https://example.com/other");

        var touched = _merger.Merge(run, Unassigned());

        Assert.Equal(2, touched.Count);
        var candidate = _candidates.GetByTopicKey("github:foo/bar")!;
        Assert.Equal(run, candidate.RunId);
        Assert.Equal(CandidateOrigin.Auto, candidate.Origin);
        Assert.Equal(CandidateStatus.New, candidate.Status);
        Assert.Equal([a, b], _findings.ListByCandidate(candidate.Id).Select(f => f.Id));
        Assert.Equal(c, Assert.Single(_findings.ListByCandidate(touched[1])).Id);
    }

    [Fact]
    public void Offener_Kandidat_wird_wieder_NEW_und_Tipp_setzt_Herkunft()
    {
        var first = NewRun();
        Add("a", "https://example.com/post");
        var id = Assert.Single(_merger.Merge(first, Unassigned()));
        _candidates.SetStatus(id, CandidateStatus.Rejected, "langweilig");

        var second = NewRun();
        Add("tip", "https://example.com/post/?utm_source=x", sourceId: null, path: FetchPath.Tip);

        Assert.Equal([id], _merger.Merge(second, Unassigned()));
        var candidate = _candidates.Get(id)!;
        Assert.Equal(CandidateStatus.New, candidate.Status);
        Assert.Null(candidate.RejectReason);
        Assert.Equal(CandidateOrigin.Tip, candidate.Origin);
        Assert.Equal(first, candidate.RunId);
    }

    [Fact]
    public void Behandeltes_Thema_ergibt_Update_Kandidaten()
    {
        var first = NewRun();
        Add("a", "https://arxiv.org/abs/2501.01234v1");
        var covered = Assert.Single(_merger.Merge(first, Unassigned()));
        _candidates.SetStatus(covered, CandidateStatus.Covered);

        var second = NewRun();
        Add("b", "https://arxiv.org/abs/2501.01234v2");
        Add("c", "https://arxiv.org/pdf/2501.01234v2.pdf");

        var update = Assert.Single(_merger.Merge(second, Unassigned()));
        var candidate = _candidates.Get(update)!;
        Assert.Equal($"arxiv:2501.01234#u{second}", candidate.TopicKey);
        Assert.Equal(covered, candidate.UpdateOfCandidateId);
        Assert.Equal(second, candidate.RunId);
        Assert.Equal(2, _findings.ListByCandidate(update).Count);
        Assert.Equal(CandidateStatus.Covered, _candidates.Get(covered)!.Status);
    }

    [Fact]
    public void Bereits_zugeordnete_Fundstuecke_bleiben_unberuehrt()
    {
        var run = NewRun();
        Add("a", "https://example.com/a");
        _merger.Merge(run, Unassigned());

        Assert.Empty(_merger.Merge(run, _findings.ListUnassignedSince(T0.AddDays(-1)).Concat([_findings.Get(1)!])));
    }

    private long NewRun() => new RunRepository(Database).Add(new Run
    {
        Trigger = RunTrigger.Scheduled,
        CollectSince = T0.AddDays(-7),
        StartedAt = T0,
        Status = RunStatus.Succeeded,
    });

    private long Add(string externalId, string url, string text = "", long? sourceId = -1, FetchPath path = FetchPath.Direct) =>
        _findings.AddIfNew(new Finding
        {
            SourceId = sourceId == -1 ? _sourceId : sourceId,
            ExternalId = externalId,
            Url = url,
            Title = externalId,
            Text = text,
            FetchPath = path,
            FirstSeenAt = T0,
        })!.Value;

    private IReadOnlyList<Finding> Unassigned() => _findings.ListUnassignedSince(T0.AddDays(-1));
}
