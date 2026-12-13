using Microsoft.Data.Sqlite;
using Mitschnitt.Core.Storage.Repositories;

namespace Mitschnitt.Core.Tests.Storage;

public sealed class CollectRepositoryTests : TempDatabase
{
    [Fact]
    public void Quellen_anlegen_lesen_aendern_loeschen()
    {
        var repository = new SourceRepository(Database);
        var id = repository.Add(new Source { Type = SourceType.GithubSearch, Value = "agent", Label = "GitHub", IsShowcaseSource = true });
        repository.Add(new Source { Type = SourceType.Reddit, Value = "LocalLLaMA", Enabled = false });

        var source = repository.Get(id)!;
        Assert.Equal(SourceType.GithubSearch, source.Type);
        Assert.True(source.IsShowcaseSource);
        Assert.True(source.Enabled);
        Assert.Null(source.LastFetchedAt);
        Assert.Equal(2, repository.List().Count);
        Assert.Single(repository.ListEnabled());

        Assert.True(repository.RecordFetch(id, "{\"since\":1}", T0, null));
        source = repository.Get(id)!;
        Assert.Equal(T0, source.LastFetchedAt);
        Assert.Equal("{\"since\":1}", source.Cursor);

        Assert.True(repository.Update(source with { Label = "Neu", Enabled = false }));
        Assert.Equal("Neu", repository.Get(id)!.Label);
        Assert.Empty(repository.ListEnabled());

        Assert.Throws<SqliteException>(() => repository.Add(new Source { Type = SourceType.Reddit, Value = "LocalLLaMA" }));
        Assert.True(repository.Delete(id));
        Assert.Null(repository.Get(id));
    }

    [Fact]
    public void Fundstuecke_werden_je_Quelle_nur_einmal_angelegt()
    {
        var sourceId = new SourceRepository(Database).Add(new Source { Type = SourceType.Feed, Value = "https://x/feed" });
        var repository = new FindingRepository(Database);

        var id = repository.AddIfNew(Finding(sourceId, "a", T0));
        Assert.NotNull(id);
        Assert.Null(repository.AddIfNew(Finding(sourceId, "a", T0)));
        Assert.NotNull(repository.AddIfNew(Finding(null, "a", T0)));
        Assert.Null(repository.AddIfNew(Finding(null, "a", T0)));

        var finding = repository.Get(id!.Value)!;
        Assert.Equal(FetchPath.WebSearch, finding.FetchPath);
        Assert.Equal(T0, finding.FirstSeenAt);
        Assert.Equal(42, finding.Engagement);
        Assert.Null(finding.PublishedAt);
    }

    [Fact]
    public void Fundstuecke_zuordnen_und_alte_ohne_Folge_loeschen()
    {
        var runId = new RunRepository(Database).Add(NewRun());
        var candidates = new CandidateRepository(Database);
        var covered = candidates.Add(new Candidate { TopicKey = "k1", RunId = runId, Kind = CandidateKind.Tool, Origin = CandidateOrigin.Auto });
        var episodeId = new EpisodeRepository(Database).Add(new Episode
        {
            RunId = runId, Kind = EpisodeKind.Short, Title = "t", Hook = "h", Script = "{}", CreatedAt = T0,
        });
        new EpisodeTopicRepository(Database).Add(new EpisodeTopic
        {
            EpisodeId = episodeId, CandidateId = covered, Position = 1, Title = "t", Summary = "s", Facts = "[]",
        });

        var repository = new FindingRepository(Database);
        var old = repository.AddIfNew(Finding(null, "old", T0.AddDays(-100)))!.Value;
        var oldInEpisode = repository.AddIfNew(Finding(null, "bound", T0.AddDays(-100)))!.Value;
        var fresh = repository.AddIfNew(Finding(null, "fresh", T0))!.Value;

        Assert.True(repository.AssignCandidate(oldInEpisode, covered));
        Assert.Single(repository.ListByCandidate(covered));
        Assert.Equal([fresh], repository.ListUnassignedSince(T0.AddDays(-1)).Select(f => f.Id));

        Assert.Equal(1, repository.DeleteOlderThan(T0.AddDays(-90)));
        Assert.Null(repository.Get(old));
        Assert.NotNull(repository.Get(oldInEpisode));
        Assert.NotNull(repository.Get(fresh));
    }

    [Fact]
    public void Kandidaten_durchlaufen_ihre_Zustaende()
    {
        var runId = new RunRepository(Database).Add(NewRun());
        var repository = new CandidateRepository(Database);
        var id = repository.Add(new Candidate { TopicKey = "openai/gpt", RunId = runId, Kind = CandidateKind.Model, Origin = CandidateOrigin.Tip });
        var update = repository.Add(new Candidate
        {
            TopicKey = $"openai/gpt#u{runId}", RunId = runId, Kind = CandidateKind.Model, Origin = CandidateOrigin.Auto, UpdateOfCandidateId = id,
        });

        Assert.Equal(CandidateStatus.New, repository.Get(id)!.Status);
        Assert.True(repository.SetScore(id, 80, "[1,2]"));
        var scored = repository.GetByTopicKey("openai/gpt")!;
        Assert.Equal(CandidateStatus.Scored, scored.Status);
        Assert.Equal(80, scored.Score);
        Assert.Equal("[1,2]", scored.InterestIds);
        Assert.Equal(CandidateOrigin.Tip, scored.Origin);

        Assert.True(repository.SetStatus(update, CandidateStatus.Rejected, "zu alt"));
        Assert.Equal("zu alt", repository.Get(update)!.RejectReason);
        Assert.Equal(id, repository.Get(update)!.UpdateOfCandidateId);

        Assert.Equal(2, repository.ListByRun(runId).Count);
        Assert.Equal([id], repository.ListByRun(runId, CandidateStatus.Scored).Select(c => c.Id));
        Assert.Throws<SqliteException>(() => repository.SetScore(id, 101, "[]"));
    }

    [Fact]
    public void Tipps_offen_uebernehmen_ablehnen_loeschen()
    {
        var runId = new RunRepository(Database).Add(NewRun());
        var episodeId = new EpisodeRepository(Database).Add(new Episode
        {
            RunId = runId, Kind = EpisodeKind.Full, Title = "t", Hook = "h", Script = "{}", CreatedAt = T0,
        });
        var repository = new TipRepository(Database);
        var taken = repository.Add(new Tip { Url = "https://a", Note = "lesen", CreatedAt = T0 });
        var rejected = repository.Add(new Tip { Url = "https://b", CreatedAt = T0.AddMinutes(1) });
        var open = repository.Add(new Tip { Url = "http://c", CreatedAt = T0.AddMinutes(2) });

        Assert.Equal([taken, rejected, open], repository.ListOpen().Select(t => t.Id));
        Assert.True(repository.MarkTaken(taken, episodeId));
        Assert.True(repository.MarkRejected(rejected, "nicht erreichbar"));
        Assert.False(repository.MarkRejected(taken, "zu spät"));

        Assert.Equal(TipStatus.Taken, repository.Get(taken)!.Status);
        Assert.Equal(episodeId, repository.Get(taken)!.EpisodeId);
        Assert.Equal("nicht erreichbar", repository.Get(rejected)!.Reason);
        Assert.Equal([open], repository.ListOpen().Select(t => t.Id));
        Assert.Equal([open, rejected, taken], repository.List().Select(t => t.Id));

        Assert.False(repository.DeleteOpen(taken));
        Assert.True(repository.DeleteOpen(open));
        Assert.Throws<SqliteException>(() => repository.Add(new Tip { Url = "ftp://x", CreatedAt = T0 }));
    }

    private static Finding Finding(long? sourceId, string externalId, DateTimeOffset seen) => new()
    {
        SourceId = sourceId, ExternalId = externalId, Url = "https://x/" + externalId, Title = "t", Text = "", Engagement = 42,
        FetchPath = FetchPath.WebSearch, FirstSeenAt = seen,
    };

    private static Run NewRun() => new() { Trigger = RunTrigger.Manual, CollectSince = T0.AddDays(-3), StartedAt = T0 };
}
