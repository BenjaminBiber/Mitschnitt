using Mitschnitt.Core.Selection;
using Mitschnitt.Core.Storage.Repositories;

namespace Mitschnitt.Core.Tests.Selection;

public sealed class RankerTests
{
    private static readonly DateTimeOffset Day1 = new(2026, 12, 1, 0, 0, 0, TimeSpan.Zero);
    private long _nextId = 1;

    private SelectableCandidate Auto(int score, long? main = null, double weight = 1, DateTimeOffset? seen = null) =>
        new()
        {
            Id = _nextId++, Origin = CandidateOrigin.Auto, Score = score, Weight = weight, MainTopicId = main,
            FirstSeenAt = seen ?? Day1,
        };

    private SelectableCandidate Tip(int score, DateTimeOffset? seen = null) =>
        new() { Id = _nextId++, Origin = CandidateOrigin.Tip, Score = score, FirstSeenAt = seen ?? Day1 };

    private SelectableCandidate Showcase(int score) => Auto(score) with { Kind = CandidateKind.Showcase };

    private SelectableCandidate InArea(int score, params string[] areas) => Auto(score) with { Areas = areas };

    private static long[] Ids(IEnumerable<SelectableCandidate> candidates) => candidates.Select(c => c.Id).ToArray();

    private static long[] Run(SelectableCandidate[] candidates, int maxTopics = 5, int minScore = 50,
        int podcastChars = 5000, int showcaseSlots = 0) =>
        Ranker.Select(candidates, maxTopics, minScore, podcastChars, showcaseSlots).Select(r => r.Id).ToArray();

    private static long[] RunSlots(SelectableCandidate[] candidates, int maxTopics = 6, int showcaseSlots = 2) =>
        Run(candidates, maxTopics, 60, 10000, showcaseSlots);

    [Fact]
    public void Nimmt_Tipps_zuerst_auch_mit_niedriger_Punktzahl()
    {
        var a = Auto(90);
        var t = Tip(10);
        Assert.Equal([t.Id, a.Id], Run([a, t]));
    }

    [Fact]
    public void Ordnet_Tipps_nach_Eingang()
    {
        var late = Tip(80, Day1.AddDays(2));
        var early = Tip(80, Day1.AddDays(1));
        Assert.Equal([early.Id, late.Id], Run([late, early]));
    }

    [Fact]
    public void Laesst_Kandidaten_unter_minScore_weg()
    {
        var low = Auto(49);
        var ok = Auto(50);
        Assert.Equal([ok.Id], Run([low, ok]));
    }

    [Fact]
    public void Sortiert_nach_Score_mal_Gewicht_bei_Gleichstand_der_aeltere_zuerst()
    {
        var a = Auto(60, weight: 2);
        var b = Auto(100, seen: Day1.AddDays(1));
        var c = Auto(100, seen: Day1);
        Assert.Equal([a.Id, c.Id, b.Id], Run([b, c, a]));
    }

    [Fact]
    public void Liefert_hoechstens_maxTopics() =>
        Assert.Equal(3, Run([Auto(90), Auto(80), Auto(70), Auto(60)], maxTopics: 3).Length);

    [Fact]
    public void Hoechstens_zwei_je_Hauptthema_solange_andere_vorhanden_sind()
    {
        var a = Auto(95, 1);
        var b = Auto(90, 1);
        var c = Auto(85, 1);
        var d = Auto(60, 2);
        Assert.Equal([a.Id, b.Id, d.Id], Run([a, b, c, d], maxTopics: 3));
    }

    [Fact]
    public void Fuellt_mit_demselben_Hauptthema_auf_wenn_keine_Alternative_bleibt() =>
        Assert.Equal(3, Run([Auto(95, 1), Auto(90, 1), Auto(85, 1)], maxTopics: 3).Length);

    [Fact]
    public void Bei_1500_Zeichen_hoechstens_zwei_Themen_Tipps_zuletzt_gestrichen()
    {
        var t = Tip(10);
        var a = Auto(90);
        var b = Auto(80);
        Assert.Equal([t.Id, a.Id], Run([a, b, t], podcastChars: 1500));
    }

    [Theory]
    [InlineData(6, 10000, 6)]
    [InlineData(6, 1500, 2)]
    [InlineData(6, 599, 0)]
    [InlineData(-1, 5000, 0)]
    public void Berechnet_das_Limit(int maxTopics, int podcastChars, int expected) =>
        Assert.Equal(expected, Ranker.Limit(maxTopics, podcastChars));

    [Fact]
    public void Markiert_das_erste_Thema_als_Hauptthema_und_nummeriert()
    {
        var result = Ranker.Select([Auto(90), Auto(80)], 5, 50, 5000, 0);
        Assert.Equal([(true, 1), (false, 2)], result.Select(r => (r.IsMain, r.Position)));
    }

    [Fact]
    public void Belegt_zwei_Plaetze_mit_den_besten_Showcases()
    {
        var others = new[] { 95, 94, 93, 92, 91, 90 }.Select(s => Auto(s)).ToArray();
        var shows = new[] { 70, 65, 62 }.Select(Showcase).ToArray();
        var result = Ranker.Select([.. shows, .. others], 6, 60, 10000, 2);
        Assert.Equal(Ids([.. others.Take(4), .. shows.Take(2)]), result.Select(r => r.Id));
        Assert.Equal(new SelectedTopic(others[0].Id, true, 1), result[0]);
    }

    [Fact]
    public void Ohne_Showcase_Plaetze_wie_bisher()
    {
        var others = new[] { 95, 94, 93, 92, 91, 90 }.Select(s => Auto(s)).ToArray();
        var shows = new[] { 70, 65 }.Select(Showcase).ToArray();
        Assert.Equal(Ids(others), RunSlots([.. shows, .. others], showcaseSlots: 0));
    }

    [Fact]
    public void Nimmt_fuenf_andere_wenn_nur_ein_Showcase_vorliegt()
    {
        var others = new[] { 95, 94, 93, 92, 91, 90 }.Select(s => Auto(s)).ToArray();
        var show = Showcase(70);
        Assert.Equal(Ids([.. others.Take(5), show]), RunSlots([show, .. others]));
    }

    [Fact]
    public void Waehlt_kein_Showcase_unter_minScore()
    {
        var others = new[] { 95, 94, 93, 92, 91, 90 }.Select(s => Auto(s)).ToArray();
        var low = Showcase(55);
        Assert.Equal(Ids(others), RunSlots([low, .. others]));
    }

    [Fact]
    public void Behandelt_die_Plaetze_als_Minimum()
    {
        var shows = new[] { 96, 95, 94 }.Select(Showcase).ToArray();
        var others = new[] { 80, 79, 78 }.Select(s => Auto(s)).ToArray();
        Assert.Equal(Ids([.. shows, .. others]), RunSlots([.. others, .. shows]));
    }

    [Fact]
    public void Gibt_bei_zwei_Plaetzen_Tipp_und_bestem_Showcase_den_Vorzug()
    {
        var t = Tip(10);
        var show = Showcase(65);
        Assert.Equal([t.Id, show.Id], RunSlots([Auto(95), show, t], maxTopics: 2));
    }
    [Fact]
    public void Gibt_einem_schwaecheren_Bereich_einen_Platz()
    {
        var ki1 = InArea(90, "ki");
        var ki2 = InArea(88, "ki");
        var ki3 = InArea(86, "ki");
        var agrar = InArea(70, "agrar");
        Assert.Equal([ki1.Id, ki2.Id, agrar.Id], Run([ki1, ki2, ki3, agrar], maxTopics: 3));
    }

    [Fact]
    public void Bereich_ohne_Kandidat_ab_minScore_bekommt_keinen_Platz()
    {
        var ki1 = InArea(90, "ki");
        var ki2 = InArea(88, "ki");
        var agrar = InArea(49, "agrar");
        Assert.Equal([ki1.Id, ki2.Id], Run([ki1, ki2, agrar], maxTopics: 2));
    }

    [Fact]
    public void Bei_zu_wenigen_Plaetzen_gewinnen_die_staerksten_Bereiche()
    {
        var ki = InArea(90, "ki");
        var ki2 = InArea(89, "ki");
        var tech = InArea(80, "tech");
        var agrar = InArea(70, "agrar");
        Assert.Equal([ki.Id, tech.Id], Run([ki, ki2, tech, agrar], maxTopics: 2));
    }

    [Fact]
    public void Ein_Kandidat_deckt_alle_seine_Bereiche_ab()
    {
        var ki = InArea(90, "ki");
        var ki2 = InArea(85, "ki");
        var both = InArea(75, "tech", "agrar");
        var agrar = InArea(72, "agrar");
        Assert.Equal([ki.Id, ki2.Id, both.Id], Run([ki, ki2, both, agrar], maxTopics: 3));
    }

    [Fact]
    public void Showcase_und_Tipp_decken_ihren_Bereich_ab()
    {
        var tip = Tip(10) with { Areas = ["agrar"] };
        var showcase = Showcase(70) with { Areas = ["tech"] };
        var ki = InArea(90, "ki");
        var ki2 = InArea(88, "ki");
        var agrar = InArea(65, "agrar");
        var tech = InArea(64, "tech");
        Assert.Equal([tip.Id, ki.Id, ki2.Id, showcase.Id],
            RunSlots([tip, showcase, ki, ki2, agrar, tech], maxTopics: 4, showcaseSlots: 1));
    }

    [Fact]
    public void Wichtiger_Bereich_bekommt_zwei_feste_Plaetze_unwichtiger_keinen()
    {
        var ki = InArea(95, "ki");
        var ki2 = InArea(94, "ki");
        var ki3 = InArea(93, "ki");
        var agrar = InArea(70, "agrar");
        var agrar2 = InArea(66, "agrar");
        var tech = InArea(80, "tech");
        var slots = new Dictionary<string, int> { ["agrar"] = 2, ["tech"] = 0, ["ki"] = 1 };

        var picked = Ranker.Select([ki, ki2, ki3, agrar, agrar2, tech], 4, 60, 10000, 0, a => slots[a])
            .Select(r => r.Id).ToArray();

        Assert.Equal([ki.Id, ki2.Id, agrar.Id, agrar2.Id], picked);
    }
}
