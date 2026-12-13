using Mitschnitt.Core.Storage;
using Mitschnitt.Core.Storage.Repositories;

namespace Mitschnitt.Core.Tests.Storage;

public sealed class RetentionServiceTests : TempDatabase, IDisposable
{
    private readonly string _work = Path.Combine(Path.GetTempPath(), "mitschnitt-retention-" + Guid.NewGuid().ToString("N"));
    private readonly FindingRepository _findings;
    private readonly RunRepository _runs;
    private readonly RetentionService _service;

    public RetentionServiceTests()
    {
        _findings = new FindingRepository(Database);
        _runs = new RunRepository(Database);
        _service = new RetentionService(_findings, _runs, _work, new FixedTime(T0));
    }

    [Fact]
    public void Fundstuecke_nach_90_Tagen_geloescht_ausser_an_Folgen_gebundene()
    {
        var runId = _runs.Add(NewRun());
        _runs.SetStatus(runId, RunStatus.Succeeded, T0.AddDays(-100));
        var candidate = new CandidateRepository(Database).Add(
            new Candidate { TopicKey = "k1", RunId = runId, Kind = CandidateKind.Tool, Origin = CandidateOrigin.Auto });
        var episodeId = new EpisodeRepository(Database).Add(
            new Episode { RunId = runId, Kind = EpisodeKind.Short, Title = "t", Hook = "h", Script = "{}", CreatedAt = T0.AddDays(-100) });
        new EpisodeTopicRepository(Database).Add(
            new EpisodeTopic { EpisodeId = episodeId, CandidateId = candidate, Position = 1, Title = "t", Summary = "s", Facts = "[]" });

        var old = AddFinding("old", T0.AddDays(-91));
        var bound = AddFinding("bound", T0.AddDays(-200));
        _findings.AssignCandidate(bound, candidate);
        var edge = AddFinding("edge", T0.AddDays(-90));
        var fresh = AddFinding("fresh", T0.AddDays(-1));

        var result = _service.Sweep();

        Assert.Equal(1, result.FindingsDeleted);
        Assert.Null(_findings.Get(old));
        Assert.NotNull(_findings.Get(bound));
        Assert.NotNull(_findings.Get(edge));
        Assert.NotNull(_findings.Get(fresh));
    }

    [Fact]
    public void Arbeitsordner_nach_Erfolg_sofort_entfernt()
    {
        var succeeded = FinishedRun(RunStatus.Succeeded, T0);
        var partial = FinishedRun(RunStatus.Partial, T0);
        var nothing = FinishedRun(RunStatus.Nothing, T0);

        var result = _service.Sweep();

        Assert.Equal(3, result.WorkFoldersDeleted);
        Assert.False(Directory.Exists(WorkFolder(succeeded)));
        Assert.False(Directory.Exists(WorkFolder(partial)));
        Assert.False(Directory.Exists(WorkFolder(nothing)));
    }

    [Fact]
    public void Arbeitsordner_nach_Fehlern_erst_nach_7_Tagen_entfernt()
    {
        var failedRecent = FinishedRun(RunStatus.Failed, T0.AddDays(-6));
        var blockedRecent = FinishedRun(RunStatus.Blocked, T0.AddDays(-1));
        var failedOld = FinishedRun(RunStatus.Failed, T0.AddDays(-7));
        var blockedOld = FinishedRun(RunStatus.Blocked, T0.AddDays(-30));

        var result = _service.Sweep();

        Assert.Equal(2, result.WorkFoldersDeleted);
        Assert.True(Directory.Exists(WorkFolder(failedRecent)));
        Assert.True(Directory.Exists(WorkFolder(blockedRecent)));
        Assert.False(Directory.Exists(WorkFolder(failedOld)));
        Assert.False(Directory.Exists(WorkFolder(blockedOld)));
    }

    [Fact]
    public void Arbeitsordner_aktiver_Laeufe_bleiben_stehen()
    {
        var paused = _runs.Add(NewRun());
        _runs.SetStatus(paused, RunStatus.Paused);
        Directory.CreateDirectory(Path.Combine(WorkFolder(paused), "analyze", "item"));

        var result = _service.Sweep();

        Assert.Equal(0, result.WorkFoldersDeleted);
        Assert.True(Directory.Exists(WorkFolder(paused)));
    }

    [Fact]
    public void Ordner_ohne_Lauf_nach_7_Tagen_entfernt_und_fremde_Ordner_bleiben()
    {
        var orphanOld = Directory.CreateDirectory(Path.Combine(_work, "9001"));
        orphanOld.LastWriteTimeUtc = T0.UtcDateTime.AddDays(-8);
        var orphanNew = Directory.CreateDirectory(Path.Combine(_work, "9002"));
        orphanNew.LastWriteTimeUtc = T0.UtcDateTime.AddDays(-1);
        var brief = Directory.CreateDirectory(Path.Combine(_work, "brief"));
        brief.LastWriteTimeUtc = T0.UtcDateTime.AddDays(-30);
        var check = Directory.CreateDirectory(Path.Combine(_work, "claude-check"));
        check.LastWriteTimeUtc = T0.UtcDateTime.AddDays(-30);

        var result = _service.Sweep();

        Assert.Equal(1, result.WorkFoldersDeleted);
        Assert.False(orphanOld.Exists);
        Assert.True(Directory.Exists(orphanNew.FullName));
        Assert.True(Directory.Exists(brief.FullName));
        Assert.True(Directory.Exists(check.FullName));
    }

    [Fact]
    public void Fehlender_Arbeitsordner_ist_kein_Fehler()
    {
        var result = _service.Sweep();

        Assert.Equal(new RetentionResult(0, 0), result);
    }

    public new void Dispose()
    {
        if (Directory.Exists(_work))
        {
            Directory.Delete(_work, recursive: true);
        }

        base.Dispose();
    }

    private long FinishedRun(RunStatus status, DateTimeOffset finishedAt)
    {
        var id = _runs.Add(NewRun());
        _runs.SetStatus(id, status, finishedAt);
        Directory.CreateDirectory(Path.Combine(WorkFolder(id), "analyze", "item"));
        File.WriteAllText(Path.Combine(WorkFolder(id), "analyze", "item", "in.txt"), "x");
        return id;
    }

    private string WorkFolder(long runId) => Path.Combine(_work, runId.ToString(System.Globalization.CultureInfo.InvariantCulture));

    private long AddFinding(string externalId, DateTimeOffset seen) => _findings.AddIfNew(new Finding
    {
        ExternalId = externalId, Url = "https://x/" + externalId, Title = "t", Text = "", FetchPath = FetchPath.WebSearch, FirstSeenAt = seen,
    })!.Value;

    private static Run NewRun() => new() { Trigger = RunTrigger.Manual, CollectSince = T0.AddDays(-3), StartedAt = T0.AddDays(-40) };

    private sealed class FixedTime(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
