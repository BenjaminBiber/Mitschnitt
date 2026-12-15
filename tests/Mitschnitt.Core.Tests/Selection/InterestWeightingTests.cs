using Mitschnitt.Core.Selection;
using Mitschnitt.Core.Storage.Repositories;
using Mitschnitt.Core.Tests.Storage;

namespace Mitschnitt.Core.Tests.Selection;

public sealed class InterestWeightingTests : TempDatabase
{
    private readonly InterestRepository _interests;
    private readonly RatingRepository _ratings;
    private readonly InterestWeighting _weighting;
    private readonly long _a;
    private readonly long _b;
    private readonly long _topicId;

    public InterestWeightingTests()
    {
        _interests = new InterestRepository(Database);
        _ratings = new RatingRepository(Database);
        var topics = new EpisodeTopicRepository(Database);
        var candidates = new CandidateRepository(Database);
        _weighting = new InterestWeighting(_ratings, topics, candidates, _interests);

        var channel = Database.AddChannel();
        _a = _interests.Add(new Interest { ChannelId = channel, Name = "A", Selected = true });
        _b = _interests.Add(new Interest { ChannelId = channel, Name = "B", Selected = false, Weight = 1.95 });
        var runId = new RunRepository(Database).Add(new Run { Trigger = RunTrigger.Manual, CollectSince = T0, StartedAt = T0 });
        var candidateId = candidates.Add(new Candidate
        {
            TopicKey = "k", RunId = runId, Kind = CandidateKind.Tool, Origin = CandidateOrigin.Auto, InterestIds = $"[{_a},{_b}]",
        });
        var episodeId = new EpisodeRepository(Database).Add(new Episode
        {
            RunId = runId, Kind = EpisodeKind.Full, Title = "t", Hook = "h", Script = "{}", CreatedAt = T0,
        });
        _topicId = topics.Add(new EpisodeTopic { EpisodeId = episodeId, CandidateId = candidateId, Position = 1, Title = "T", Summary = "s", Facts = "[]" });
    }

    private double Weight(long id) => _interests.Get(id)!.Weight;

    [Fact]
    public void Hoch_erhoeht_alle_zugeordneten_Themen_bis_zur_Grenze()
    {
        Assert.True(_weighting.Rate(_topicId, RatingValue.Up, T0));

        Assert.Equal(1.1, Weight(_a));
        Assert.Equal(2.0, Weight(_b));
        var rating = _ratings.GetByEpisodeTopic(_topicId)!;
        Assert.Equal(RatingValue.Up, rating.Value);
        Assert.Equal(new Dictionary<long, double> { [_a] = 0.1, [_b] = 0.05 }, InterestWeighting.ParseDelta(rating.AppliedDelta));
    }

    [Fact]
    public void Aenderung_nimmt_die_alte_Wirkung_zurueck()
    {
        _weighting.Rate(_topicId, RatingValue.Up, T0);
        _weighting.Rate(_topicId, RatingValue.Down, T0.AddMinutes(1));

        Assert.Equal(0.85, Weight(_a));
        Assert.Equal(1.8, Weight(_b));
        Assert.Equal(RatingValue.Down, _ratings.GetByEpisodeTopic(_topicId)!.Value);
    }

    [Fact]
    public void Entfernen_stellt_die_Gewichte_wieder_her()
    {
        _weighting.Rate(_topicId, RatingValue.Up, T0);
        _weighting.Rate(_topicId, null, T0.AddMinutes(1));

        Assert.Equal(1.0, Weight(_a));
        Assert.Equal(1.95, Weight(_b));
        Assert.Null(_ratings.GetByEpisodeTopic(_topicId));
    }

    [Fact]
    public void Wiederholte_Bewertung_wirkt_nur_einmal()
    {
        _weighting.Rate(_topicId, RatingValue.Down, T0);
        _weighting.Rate(_topicId, RatingValue.Down, T0.AddMinutes(1));

        Assert.Equal(0.85, Weight(_a));
    }

    [Fact]
    public void Untere_Grenze_0_2()
    {
        _interests.SetWeight(_a, 0.3);
        _weighting.Rate(_topicId, RatingValue.Down, T0);
        Assert.Equal(0.2, Weight(_a));

        _weighting.Rate(_topicId, null, T0);
        Assert.Equal(0.3, Weight(_a));
    }

    [Fact]
    public void Runter_mit_Grund_speichert_ihn_und_aendert_kein_Gewicht()
    {
        Assert.True(_weighting.Rate(_topicId, RatingValue.Down, T0, "  Maschine zu groß für meinen Betrieb "));

        Assert.Equal(1.0, Weight(_a));
        Assert.Equal(1.95, Weight(_b));
        var rating = _ratings.GetByEpisodeTopic(_topicId)!;
        Assert.Equal("Maschine zu groß für meinen Betrieb", rating.Reason);
        Assert.Empty(InterestWeighting.ParseDelta(rating.AppliedDelta));
    }

    [Fact]
    public void Nachgereichter_Grund_nimmt_die_Abwertung_zurueck()
    {
        _weighting.Rate(_topicId, RatingValue.Down, T0);
        Assert.Equal(0.85, Weight(_a));

        _weighting.Rate(_topicId, RatingValue.Down, T0.AddMinutes(1), "zu teuer");

        Assert.Equal(1.0, Weight(_a));
        Assert.Equal(1.95, Weight(_b));
    }

    [Theory]
    [InlineData(RatingValue.Up, "toll")]
    [InlineData(RatingValue.Down, "   ")]
    public void Grund_nur_zu_runter_und_nicht_leer(RatingValue value, string reason)
    {
        _weighting.Rate(_topicId, value, T0, reason);

        Assert.Null(_ratings.GetByEpisodeTopic(_topicId)!.Reason);
        Assert.NotEmpty(InterestWeighting.ParseDelta(_ratings.GetByEpisodeTopic(_topicId)!.AppliedDelta));
    }

    [Fact]
    public void Unbekannter_Themenbeitrag_gibt_false() => Assert.False(_weighting.Rate(999, RatingValue.Up, T0));

    [Fact]
    public void Unlesbares_Delta_ist_leer() => Assert.Empty(InterestWeighting.ParseDelta("kaputt"));
}
