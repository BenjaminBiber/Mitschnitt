using Microsoft.Data.Sqlite;
using Mitschnitt.Core.Storage.Repositories;

namespace Mitschnitt.Core.Tests.Storage;

public sealed class EpisodeRepositoryTests : TempDatabase
{
    [Fact]
    public void Folge_mit_Themen_und_Bewertungen()
    {
        var runId = new RunRepository(Database).Add(new Run { Trigger = RunTrigger.Manual, CollectSince = T0, StartedAt = T0 });
        var episodes = new EpisodeRepository(Database);
        var episodeId = episodes.Add(new Episode
        {
            RunId = runId, Kind = EpisodeKind.Full, Title = "Folge 1", Hook = "Neu", Script = "{\"dialogue\":[]}", CreatedAt = T0,
        });
        Assert.Throws<SqliteException>(() => episodes.Add(new Episode
        {
            RunId = runId, Kind = EpisodeKind.Nothing, Title = "x", Hook = "x", Script = "{}", CreatedAt = T0,
        }));

        var episode = episodes.GetByRun(runId)!;
        Assert.Equal(EpisodeKind.Full, episode.Kind);
        Assert.Null(episode.AudioVoice);
        Assert.Null(episode.ExportStatus);

        Assert.True(episodes.SetAudio(episodeId, "media/1.mp3", AudioVoice.Windows, 312));
        Assert.True(episodes.SetExport(episodeId, null, ExportStatus.Failed, "Ordner fehlt"));
        episode = episodes.Get(episodeId)!;
        Assert.Equal(AudioVoice.Windows, episode.AudioVoice);
        Assert.Equal(312, episode.DurationSeconds);
        Assert.Equal(ExportStatus.Failed, episode.ExportStatus);
        Assert.Equal("Ordner fehlt", episode.Notes);
        Assert.Single(episodes.List());

        var topics = new EpisodeTopicRepository(Database);
        var second = topics.Add(new EpisodeTopic
        {
            EpisodeId = episodeId, Position = 2, IsShowcase = true, IsTip = true, Title = "B", Summary = "s", Facts = "[{}]",
            Suggestion = "{\"projectId\":1}",
        });
        var first = topics.Add(new EpisodeTopic
        {
            EpisodeId = episodeId, Position = 1, IsMain = true, IsUpdate = true, UpdateOfEpisodeId = episodeId, Title = "A", Summary = "s",
            Facts = "[{}]", Links = "[{\"type\":\"REPO\"}]",
        });
        Assert.Throws<SqliteException>(() => topics.Add(new EpisodeTopic
        {
            EpisodeId = episodeId, Position = 1, Title = "C", Summary = "s", Facts = "[]",
        }));

        Assert.Equal([first, second], topics.ListByEpisode(episodeId).Select(t => t.Id));
        var main = topics.Get(first)!;
        Assert.True(main.IsMain);
        Assert.True(main.IsUpdate);
        Assert.False(main.IsTip);
        Assert.Equal("[]", main.OpenQuestions);
        Assert.Equal("[]", main.Background);
        Assert.True(topics.SetAnalysis(first, "neu", "[{}]", """[{"question":"Q","answer":"A","sourceUrl":"https://h.example"}]""", "[]", "[]", "[]", null));
        Assert.Contains("https://h.example", topics.Get(first)!.Background, StringComparison.Ordinal);
        Assert.Equal("[{\"type\":\"REPO\"}]", main.Links);
        Assert.Equal("{\"projectId\":1}", topics.Get(second)!.Suggestion);

        var ratings = new RatingRepository(Database);
        var ratingId = ratings.Upsert(new Rating { EpisodeTopicId = first, Value = RatingValue.Up, AppliedDelta = "{\"1\":0.1}", RatedAt = T0 });
        Assert.Equal(ratingId, ratings.Upsert(new Rating { EpisodeTopicId = first, Value = RatingValue.Down, RatedAt = T0.AddMinutes(1) }));
        var rating = ratings.GetByEpisodeTopic(first)!;
        Assert.Equal(RatingValue.Down, rating.Value);
        Assert.Equal("{}", rating.AppliedDelta);
        Assert.Equal(T0.AddMinutes(1), rating.RatedAt);
        ratings.Upsert(new Rating { EpisodeTopicId = second, Value = RatingValue.Up, RatedAt = T0 });
        Assert.Equal([first, second], ratings.ListByEpisode(episodeId).Select(r => r.EpisodeTopicId));
        Assert.True(ratings.DeleteByEpisodeTopic(second));
        Assert.Null(ratings.GetByEpisodeTopic(second));
    }

    [Fact]
    public void Kandidaten_Themenbeitraege_ueber_Folgen()
    {
        var runId = new RunRepository(Database).Add(new Run { Trigger = RunTrigger.Manual, CollectSince = T0, StartedAt = T0 });
        var candidateId = new CandidateRepository(Database).Add(new Candidate
        {
            TopicKey = "k", RunId = runId, Kind = CandidateKind.Research, Origin = CandidateOrigin.Auto,
        });
        var episodeId = new EpisodeRepository(Database).Add(new Episode
        {
            RunId = runId, Kind = EpisodeKind.Short, Title = "t", Hook = "h", Script = "{}", CreatedAt = T0,
        });
        var topics = new EpisodeTopicRepository(Database);
        topics.Add(new EpisodeTopic { EpisodeId = episodeId, CandidateId = candidateId, Position = 1, Title = "t", Summary = "s", Facts = "[]" });

        Assert.Equal(candidateId, Assert.Single(topics.ListByCandidate(candidateId)).CandidateId);
    }

    [Fact]
    public void Loeschen_entfernt_Themen_und_Bewertungen_und_loest_Tipps()
    {
        var runId = new RunRepository(Database).Add(new Run { Trigger = RunTrigger.Manual, CollectSince = T0, StartedAt = T0 });
        var episodes = new EpisodeRepository(Database);
        var episodeId = episodes.Add(new Episode { RunId = runId, Kind = EpisodeKind.Full, Title = "t", Hook = "h", Script = "{}", CreatedAt = T0 });
        var topics = new EpisodeTopicRepository(Database);
        var topicId = topics.Add(new EpisodeTopic { EpisodeId = episodeId, Position = 1, Title = "t", Summary = "s", Facts = "[]" });
        topics.Add(new EpisodeTopic { EpisodeId = episodeId, Position = 2, Title = "u", Summary = "s", Facts = "[]" });
        new RatingRepository(Database).Upsert(new Rating { EpisodeTopicId = topicId, Value = RatingValue.Up, RatedAt = T0 });
        Assert.Equal(2, topics.CountByEpisode()[episodeId]);

        Assert.True(episodes.Delete(episodeId));

        Assert.Null(episodes.Get(episodeId));
        Assert.Empty(topics.ListByEpisode(episodeId));
        Assert.Null(new RatingRepository(Database).GetByEpisodeTopic(topicId));
        Assert.Empty(topics.CountByEpisode());
        Assert.False(episodes.Delete(episodeId));
    }
}
