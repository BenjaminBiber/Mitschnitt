using Mitschnitt.Core.Bridge;
using Mitschnitt.Core.Pipeline.Steps;
using Mitschnitt.Core.Storage.Repositories;
using Mitschnitt.Core.Tests.Storage;
using Mitschnitt.Core.Tips;

namespace Mitschnitt.Core.Tests.Tips;

public sealed class TipServiceTests : TempDatabase
{
    private readonly TipRepository _tips;
    private readonly FindingRepository _findings;
    private readonly TipService _service;

    public TipServiceTests()
    {
        _tips = new TipRepository(Database);
        _findings = new FindingRepository(Database);
        _service = new TipService(_tips, _findings, new FixedTime(T0));
    }

    [Fact]
    public void Add_legt_offenen_Tipp_mit_gekuerzter_Notiz_an()
    {
        var tip = _service.Add("  https://example.com/tool  ", "  schau mal  ");

        Assert.True(tip.Id > 0);
        var stored = Assert.Single(_service.List());
        Assert.Equal("https://example.com/tool", stored.Url);
        Assert.Equal("schau mal", stored.Note);
        Assert.Equal(TipStatus.Open, stored.Status);
        Assert.Equal(T0, stored.CreatedAt);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("  ")]
    [InlineData("example.com/tool")]
    [InlineData("/relativ")]
    [InlineData("ftp://example.com/file")]
    [InlineData("file:///C:/geheim.txt")]
    [InlineData("javascript:alert(1)")]
    public void Add_weist_ungueltige_Adresse_ab(string? url)
    {
        var error = Assert.Throws<BridgeException>(() => _service.Add(url, null));

        Assert.Equal(BridgeErrorCodes.Validation, error.Code);
        Assert.Empty(_service.List());
    }

    [Fact]
    public void Add_weist_zu_lange_Notiz_ab()
    {
        var error = Assert.Throws<BridgeException>(() => _service.Add("https://example.com", new string('x', TipService.MaxNoteLength + 1)));

        Assert.Equal(BridgeErrorCodes.Validation, error.Code);
    }

    [Fact]
    public void Delete_loescht_nur_offene_Tipps()
    {
        var open = _service.Add("https://example.com/a", null);
        var rejected = _service.Add("https://example.com/b", null);
        _tips.MarkRejected(rejected.Id, "nicht erreichbar");

        _service.Delete(open.Id);

        Assert.Equal(BridgeErrorCodes.Conflict, Assert.Throws<BridgeException>(() => _service.Delete(rejected.Id)).Code);
        Assert.Equal(BridgeErrorCodes.NotFound, Assert.Throws<BridgeException>(() => _service.Delete(open.Id)).Code);
        Assert.Equal(rejected.Id, Assert.Single(_service.List()).Id);
    }

    [Fact]
    public void MarkTaken_uebernimmt_Tipps_der_Kandidaten_in_die_Folge()
    {
        var tip = _service.Add("https://example.com/a", null);
        var other = _service.Add("https://example.com/b", null);
        var runId = new RunRepository(Database).Add(new Run { Trigger = RunTrigger.Manual, CollectSince = T0, StartedAt = T0 });
        var episodeId = new EpisodeRepository(Database).Add(new Episode
        {
            RunId = runId, Kind = EpisodeKind.Full, Title = "", Hook = "", Script = "{}", CreatedAt = T0,
        });
        var candidateId = new CandidateRepository(Database).Add(new Candidate
        {
            TopicKey = "example.com/a", RunId = runId, Kind = CandidateKind.Other, Origin = CandidateOrigin.Tip,
        });
        var findingId = _findings.AddIfNew(new Finding
        {
            SourceId = null, ExternalId = MergeStep.TipExternalId(tip.Id), Url = tip.Url, Title = tip.Url, Text = "",
            FetchPath = FetchPath.Tip, FirstSeenAt = T0,
        });
        _findings.AssignCandidate(findingId!.Value, candidateId);

        Assert.Equal(1, _service.MarkTaken(episodeId, [candidateId, candidateId]));

        var taken = _tips.Get(tip.Id)!;
        Assert.Equal(TipStatus.Taken, taken.Status);
        Assert.Equal(episodeId, taken.EpisodeId);
        Assert.Equal(TipStatus.Open, _tips.Get(other.Id)!.Status);
    }

    [Theory]
    [InlineData("tip:12", true, 12)]
    [InlineData("tip:", false, 0)]
    [InlineData("tip:-3", false, 0)]
    [InlineData("hn:12", false, 0)]
    public void TipExternalId_wird_gelesen(string externalId, bool ok, long expected)
    {
        Assert.Equal(ok, MergeStep.TryParseTipExternalId(externalId, out var id));
        Assert.Equal(expected, id);
    }

    private sealed class FixedTime(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
