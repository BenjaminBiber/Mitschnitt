using Mitschnitt.Core.Episodes;
using Mitschnitt.Core.Hosting;
using Mitschnitt.Core.Storage.Repositories;
using Mitschnitt.Core.Tests.Storage;

namespace Mitschnitt.Core.Tests.Episodes;

public sealed class EpisodeArchiveTests : TempDatabase
{
    private readonly AppPaths _paths;
    private readonly EpisodeArchive _archive;

    public EpisodeArchiveTests()
    {
        _paths = new AppPaths(Path.Combine(Path.GetDirectoryName(Database.Path)!, "app"));
        _paths.EnsureCreated();
        _archive = new EpisodeArchive(
            new EpisodeRepository(Database), new EpisodeTopicRepository(Database), new RatingRepository(Database), new RunRepository(Database), _paths);
    }

    [Fact]
    public void Liste_neueste_zuerst_mit_Themenanzahl_und_Kennzeichen()
    {
        var older = AddEpisode(T0, EpisodeKind.Nothing, audioFile: null, voice: null);
        var newer = AddEpisode(T0.AddDays(3), EpisodeKind.Full, audioFile: "2026/folge 2.mp3", voice: AudioVoice.Windows, duration: 372);
        AddTopic(newer, 1);
        AddTopic(newer, 2);

        var list = _archive.List();

        Assert.Equal([newer, older], list.Select(e => e.Id));
        var first = list[0];
        Assert.Equal("FULL", first.Kind);
        Assert.Equal(2, first.TopicCount);
        Assert.Equal(372, first.DurationSeconds);
        Assert.True(first.UsesFallbackVoice);
        Assert.False(first.IsNothing);
        Assert.Equal("https://media.mitschnitt.invalid/2026/folge%202.mp3", first.AudioUrl);
        var second = list[1];
        Assert.Equal("NOTHING", second.Kind);
        Assert.True(second.IsNothing);
        Assert.Equal(0, second.TopicCount);
        Assert.Null(second.AudioUrl);
        Assert.Equal(newer, _archive.Latest()!.Id);
    }

    [Fact]
    public void Detail_nennt_Kanal_Art_und_fehlende_Kanaele()
    {
        var run = new RunRepository(Database).Add(new Run { Trigger = RunTrigger.Manual, CollectSince = T0, StartedAt = T0 });
        var id = new EpisodeRepository(Database).Add(new Episode
        {
            RunId = run, Kind = EpisodeKind.Short, Title = "t", Hook = "h", Script = "{}", CreatedAt = T0, MissingChannels = ["Garten"],
        });
        var channel = Database.AddChannel("Hof");
        new EpisodeTopicRepository(Database).Add(new EpisodeTopic
        {
            EpisodeId = id, Position = 1, Title = "a", Summary = "s", Facts = "[]", ChannelId = channel, ChannelName = "Hof", Depth = TopicDepth.Brief,
        });
        AddTopic(id, 2);

        var detail = _archive.Get(id)!;
        Assert.Equal(["Garten"], detail.MissingChannels);
        Assert.Equal((channel, "Hof", "BRIEF"), (detail.Topics[0].ChannelId!.Value, detail.Topics[0].ChannelName, detail.Topics[0].Depth));
        Assert.Equal((null, null, "DEEP"), (detail.Topics[1].ChannelId, detail.Topics[1].ChannelName, detail.Topics[1].Depth));

        new ChannelRepository(Database).Delete(channel);
        Assert.Equal((null, "Hof"), (_archive.Get(id)!.Topics[0].ChannelId, _archive.Get(id)!.Topics[0].ChannelName));
    }

    [Fact]
    public void Detail_mit_Themen_Skript_Bewertung_und_Hinweisen()
    {
        var runs = new RunRepository(Database);
        var episodeId = AddEpisode(T0, EpisodeKind.Full, "1.mp3", AudioVoice.Elevenlabs, notes: "Export fehlgeschlagen");
        runs.SetNotes(new EpisodeRepository(Database).Get(episodeId)!.RunId, "[\"Quelle X ausgefallen\",\"Export fehlgeschlagen\"]");
        var main = AddTopic(episodeId, 1, isMain: true, facts: "[{\"text\":\"A\",\"sourceUrl\":\"https://a.example\"}]",
            background: "[{\"question\":\"Wie?\",\"answer\":\"So.\",\"sourceUrl\":\"https://wiki.example\"}]",
            links: "[{\"type\":\"REPO\",\"url\":\"https://github.com/x\",\"label\":\"Repo\"}]", suggestion: "{\"projectName\":\"Mitschnitt\"}");
        var broken = AddTopic(episodeId, 2, facts: "kein json", links: "{}", suggestion: "[1]");
        new RatingRepository(Database).Upsert(new Rating { EpisodeTopicId = main, Value = RatingValue.Down, Reason = "zu groß", RatedAt = T0 });

        var detail = _archive.Get(episodeId)!;

        Assert.Equal(episodeId, detail.Episode.Id);
        Assert.Equal(2, detail.Episode.TopicCount);
        Assert.Equal("A", detail.Script["dialogue"]![0]!["text"]!.GetValue<string>());
        Assert.Equal(["Export fehlgeschlagen", "Quelle X ausgefallen"], detail.Notes);
        Assert.Equal([main, broken], detail.Topics.Select(t => t.Id));
        var first = detail.Topics[0];
        Assert.True(first.IsMain);
        Assert.Equal("DOWN", first.Rating);
        Assert.Equal("zu groß", first.RatingReason);
        Assert.Equal("https://a.example", first.Facts[0]!["sourceUrl"]!.GetValue<string>());
        Assert.Equal("REPO", first.Links[0]!["type"]!.GetValue<string>());
        Assert.Equal("https://wiki.example", first.Background[0]!["sourceUrl"]!.GetValue<string>());
        Assert.Equal("Mitschnitt", first.Suggestion!["projectName"]!.GetValue<string>());
        var second = detail.Topics[1];
        Assert.Null(second.Rating);
        Assert.Null(second.RatingReason);
        Assert.Empty(second.Facts);
        Assert.Empty(second.Links);
        Assert.Empty(second.Background);
        Assert.Null(second.Suggestion);
        Assert.Null(_archive.Get(episodeId + 100));
    }

    [Fact]
    public void Loeschen_entfernt_Folge_und_Audio_aber_nie_die_Kopie_im_Ausgabeordner()
    {
        var export = Path.Combine(_paths.Root, "export", "Mitschnitt 2026-03-01 – Folge.mp3");
        Directory.CreateDirectory(Path.GetDirectoryName(export)!);
        File.WriteAllText(export, "mp3");
        var audio = Path.Combine(_paths.Media, "1.mp3");
        File.WriteAllText(audio, "mp3");
        var episodeId = AddEpisode(T0, EpisodeKind.Full, "1.mp3", AudioVoice.Elevenlabs, exportPath: export);
        AddTopic(episodeId, 1);

        Assert.True(_archive.Delete(episodeId));

        Assert.Null(_archive.Get(episodeId));
        Assert.Empty(new EpisodeTopicRepository(Database).ListByEpisode(episodeId));
        Assert.False(File.Exists(audio));
        Assert.True(File.Exists(export));
        Assert.False(_archive.Delete(episodeId));
    }

    [Fact]
    public void Ablageort_bevorzugt_Ausgabeordner_dann_Archiv_dann_Medienordner()
    {
        var export = Path.Combine(_paths.Root, "out.mp3");
        var audio = Path.Combine(_paths.Media, "1.mp3");
        var episodeId = AddEpisode(T0, EpisodeKind.Full, "1.mp3", AudioVoice.Elevenlabs, exportPath: export);

        Assert.Equal(_paths.Media, _archive.Location(episodeId));
        File.WriteAllText(audio, "mp3");
        Assert.Equal(audio, _archive.Location(episodeId));
        File.WriteAllText(export, "mp3");
        Assert.Equal(export, _archive.Location(episodeId));
        Assert.Null(_archive.Location(episodeId + 100));
    }

    private long AddEpisode(
        DateTimeOffset at, EpisodeKind kind, string? audioFile, AudioVoice? voice, int? duration = null, string? notes = null, string? exportPath = null)
    {
        var runId = new RunRepository(Database).Add(new Run
        {
            Trigger = RunTrigger.Manual, Status = RunStatus.Succeeded, CollectSince = at, StartedAt = at, FinishedAt = at,
        });
        return new EpisodeRepository(Database).Add(new Episode
        {
            RunId = runId, Kind = kind, Title = "Folge", Hook = "Hook", Script = "{\"dialogue\":[{\"speaker\":\"A\",\"text\":\"A\"}]}",
            AudioFile = audioFile, AudioVoice = voice, DurationSeconds = duration, Notes = notes, ExportPath = exportPath, CreatedAt = at,
        });
    }

    private long AddTopic(long episodeId, int position, bool isMain = false, string facts = "[]", string links = "[]", string? suggestion = null,
        string background = "[]") =>
        new EpisodeTopicRepository(Database).Add(new EpisodeTopic
        {
            EpisodeId = episodeId, Position = position, IsMain = isMain, Title = $"Thema {position}", Summary = "s", Facts = facts, Links = links,
            Background = background,
            Suggestion = suggestion,
        });
}
