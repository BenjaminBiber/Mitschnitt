using Microsoft.Extensions.Time.Testing;
using Mitschnitt.Core.Bridge;
using Mitschnitt.Core.Channels;
using Mitschnitt.Core.Overview;
using Mitschnitt.Core.Scheduling;
using Mitschnitt.Core.Selection;
using Mitschnitt.Core.Settings;
using Mitschnitt.Core.Storage.Repositories;
using Mitschnitt.Core.Tests.Storage;
using Mitschnitt.Core.Tips;

namespace Mitschnitt.Core.Tests.Overview;

public sealed class OverviewTests : TempDatabase
{
    private readonly FakeTimeProvider _time = new(T0);
    private readonly SettingsStore _settings;
    private readonly long _ki;
    private readonly long _hof;
    private readonly long _run;
    private int _next;

    public OverviewTests()
    {
        _settings = new SettingsStore(Path.Combine(Path.GetDirectoryName(Database.Path)!, "settings.json"));
        _ki = Database.AddChannel("KI");
        _hof = Database.AddChannel("Hof");
        _run = Runs.Add(new Run { Kind = RunKind.Overview, Trigger = RunTrigger.Manual, CollectSince = T0, StartedAt = T0 });
    }

    private RunRepository Runs => new(Database);

    private ChannelRepository Channels => new(Database);

    private CandidateRepository Candidates => new(Database);

    private FindingRepository Findings => new(Database);

    private ChannelItemRepository Items => new(Database);

    private SourceRepository Sources => new(Database);

    private InterestRepository Interests => new(Database);

    private EpisodeTopicRepository Topics => new(Database);

    private TipRepository Tips => new(Database);

    private ItemRatingRepository ItemRatings => new(Database);

    private InterestWeighting Weighting => new(new RatingRepository(Database), Topics, Candidates, Interests, ItemRatings, Items);

    private OverviewFeedback Feedback => new(Candidates, Findings, Topics, Weighting, Tips, new TipService(Tips, Findings, _time), _time);

    private OverviewReader Reader => new(
        new ChannelCatalog(Channels, Interests, Sources, new SourceChannelRepository(Database), new SourceBlockRepository(Database), _time),
        Database.Scopes(_settings, _time), new ChannelRanking(Candidates, Findings, Items, Interests), Candidates, Findings, Sources,
        new EpisodeRepository(Database), Topics, new RatingRepository(Database), ItemRatings, Tips, Runs, new RunStepRepository(Database), _settings,
        new OverviewSchedule(new ScheduleCalculator(_time, TimeZoneInfo.Utc), Runs, Channels, _time));

    private long AddItem(string title, int score, string[] urls, long? channel = null, DateTimeOffset? published = null, long? source = null, long[]? interests = null)
    {
        var id = Candidates.Add(new Candidate { TopicKey = TopicKey.For(urls[0]), RunId = _run, Kind = CandidateKind.Tool, Origin = CandidateOrigin.Auto });
        foreach (var url in urls)
        {
            Findings.AddIfNew(new Finding
            {
                ExternalId = $"f{++_next}", SourceId = source, Url = url, Title = title, Text = "", PublishedAt = published, FetchPath = FetchPath.Direct,
                FirstSeenAt = T0.AddHours(-1), CandidateId = id,
            });
        }

        Candidates.SetClassification(Candidates.Get(id)! with { Score = score, Sentence = $"Satz zu {title}.", ScoredAt = T0, ScoredRunId = _run, ScoredChannelIds = [_ki, _hof] });
        Items.Upsert(new ChannelItem { ChannelId = channel ?? _ki, CandidateId = id, Score = score, InterestIds = interests ?? [], ScoredAt = T0 });
        return id;
    }

    private OverviewChannel Ki() => Reader.Get().Channels.Single(c => c.Id == _ki);

    [Fact]
    public void Mehrere_unabhaengige_Quellen_stehen_vor_gleicher_Punktzahl_aus_einer()
    {
        AddItem("Einzeln", 70, ["https://a.example/1", "https://blog.a.example/1"]);
        var three = AddItem("Dreifach", 70, ["https://b.example/1", "https://c.example/1", "https://www.d.example/1"]);

        var items = Ki().Items;

        Assert.Equal(["Dreifach", "Einzeln"], items.Select(i => i.Title));
        Assert.Equal(three, items[0].CandidateId);
        Assert.Equal((3, 1), (items[0].ProviderCount, items[1].ProviderCount));
        Assert.Equal(["b.example", "c.example", "d.example"], items[0].Sources.Select(s => s.Label));
        Assert.Equal("Satz zu Dreifach.", items[0].Sentence);
    }

    [Fact]
    public void Gleicher_Rang_datiert_vor_undatiert_und_neu_vor_alt()
    {
        AddItem("Undatiert", 70, ["https://a.example/1"]);
        AddItem("Alt", 70, ["https://b.example/1"], published: T0.AddDays(-3));
        AddItem("Neu", 70, ["https://c.example/1"], published: T0.AddDays(-1));
        AddItem("Zu alt", 99, ["https://d.example/1"], published: T0.AddDays(-9));

        var items = Ki().Items;

        Assert.Equal(["Neu", "Alt", "Undatiert"], items.Select(i => i.Title));
        Assert.Equal([true, true, false], items.Select(i => i.Dated));
    }

    [Fact]
    public void Schwelle_Hoechstzahl_und_Pause_des_Kanals_gelten_sofort()
    {
        for (var i = 0; i < 4; i++)
        {
            AddItem($"M{i}", 60 + (i * 10), [$"https://a{i}.example/1"]);
        }

        Channels.Update(Channels.Get(_ki)! with { MinScore = 70, MaxOverviewItems = 2 });
        var channel = Ki();
        Assert.Equal((3, 2), (channel.Total, channel.Items.Count));
        Assert.Equal("M3", channel.Items[0].Title);

        Channels.Update(Channels.Get(_ki)! with { Active = false });
        channel = Ki();
        Assert.False(channel.Active);
        Assert.Empty(channel.Items);
    }

    [Fact]
    public void Meldung_in_zwei_Kanaelen_steht_in_beiden_und_gesperrte_in_keinem()
    {
        var id = AddItem("Beides", 80, ["https://a.example/1"]);
        Items.Upsert(new ChannelItem { ChannelId = _hof, CandidateId = id, Score = 65, InterestIds = [], ScoredAt = T0 });

        Assert.All(Reader.Get().Channels, c => Assert.Equal(id, Assert.Single(c.Items).CandidateId));

        new SourceBlockRepository(Database).Add(new SourceBlock { Kind = SourceBlockKind.Domain, Value = "a.example", CreatedAt = T0 });
        Assert.All(Reader.Get().Channels, c => Assert.Empty(c.Items));
    }

    [Fact]
    public void Unversorgt_wartende_und_Stand()
    {
        var pending = Candidates.Add(new Candidate { TopicKey = "neu", RunId = _run, Kind = CandidateKind.Other, Origin = CandidateOrigin.Auto });
        Findings.AddIfNew(new Finding { ExternalId = "n", Url = "https://n.example", Title = "n", Text = "", FetchPath = FetchPath.Direct, FirstSeenAt = T0, CandidateId = pending });
        var steps = new RunStepRepository(Database);
        steps.Finish(steps.Start(_run, "MERGE", "", T0), RunStepStatus.Done, "{}", null, T0.AddMinutes(1));

        var data = Reader.Get();

        Assert.All(data.Channels, c => Assert.True(c.Unsupplied));
        Assert.Equal((1, T0.AddMinutes(1)), (data.Pending, data.UpdatedAt!.Value));
        var status = Reader.Status(_settings.Load());
        Assert.Equal((1, _run), (status.Pending, status.LastRun!.Id));
        Assert.NotNull(status.NextRunAt);
    }

    [Fact]
    public void Bewertung_wirkt_auf_die_Stichworte_des_Kanals_und_laesst_sich_zuruecknehmen()
    {
        var keyword = Interests.Add(new Interest { ChannelId = _ki, Name = "A", Selected = true });
        var other = Interests.Add(new Interest { ChannelId = _hof, Name = "B", Selected = true });
        var id = AddItem("X", 80, ["https://a.example/1"], interests: [keyword]);
        Items.Upsert(new ChannelItem { ChannelId = _hof, CandidateId = id, Score = 80, InterestIds = [other], ScoredAt = T0 });

        Feedback.Rate(id, _ki, RatingValue.Up, null);
        Assert.Equal((1.1, 1.0), (Interests.Get(keyword)!.Weight, Interests.Get(other)!.Weight));
        Assert.Equal("UP", Ki().Items[0].Rating);

        Feedback.Rate(id, _ki, RatingValue.Down, " zu werblich ");
        Assert.Equal(1.0, Interests.Get(keyword)!.Weight);
        Assert.Equal(("DOWN", "zu werblich"), (Ki().Items[0].Rating, Ki().Items[0].RatingReason));
        var recent = Assert.Single(new RatingRepository(Database).ListRecentForChannel(_ki, 5));
        Assert.Equal(("X", "zu werblich"), (recent.Title, recent.Reason));

        Feedback.Rate(id, _ki, null, null);
        Assert.Null(Ki().Items[0].Rating);
        Assert.Throws<BridgeException>(() => Feedback.Rate(999, _ki, RatingValue.Up, null));
    }

    [Fact]
    public void Meldung_aus_einer_Folge_teilt_ihre_Bewertung_mit_dem_Folgenthema()
    {
        var keyword = Interests.Add(new Interest { ChannelId = _ki, Name = "A", Selected = true });
        var id = AddItem("X", 80, ["https://a.example/1"], interests: [keyword]);
        Candidates.SetClassification(Candidates.Get(id)! with { InterestIds = $"[{keyword}]" });
        Feedback.Rate(id, _ki, RatingValue.Up, null);

        var episode = new EpisodeRepository(Database).Add(new Episode { RunId = _run, Kind = EpisodeKind.Short, Title = "Folge 1", Hook = "", Script = "{}", CreatedAt = T0 });
        var topic = Topics.Add(new EpisodeTopic { EpisodeId = episode, CandidateId = id, Position = 1, Title = "X", Summary = "", Facts = "[]" });
        Weighting.Rate(topic, RatingValue.Up, T0);

        // Nicht doppelt: Die Bewertung des Folgenthemas löst die aus dem Überblick ab.
        Assert.Equal(1.1, Interests.Get(keyword)!.Weight);
        Assert.Null(ItemRatings.Get(id));
        Feedback.Rate(id, _ki, RatingValue.Down, null);
        Assert.Equal(0.85, Interests.Get(keyword)!.Weight);
        var item = Ki().Items[0];
        Assert.Equal(("DOWN", "Folge 1", episode), (item.Rating, item.EpisodeTitle, item.EpisodeId!.Value));
    }

    [Fact]
    public void Vormerken_legt_genau_einen_Tipp_an()
    {
        var id = AddItem("X", 80, ["https://a.example/1?utm_source=x"]);

        var tip = Feedback.AddTip(id);

        Assert.Equal("https://a.example/1?utm_source=x", tip.Url);
        Assert.True(Ki().Items[0].Tipped);
        Assert.Equal(BridgeErrorCodes.Conflict, Assert.Throws<BridgeException>(() => Feedback.AddTip(id)).Code);
    }
}
