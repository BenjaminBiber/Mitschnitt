using Mitschnitt.Core.Selection;
using Mitschnitt.Core.Storage.Repositories;

namespace Mitschnitt.Core.Tests.Selection;

public sealed class EpisodePlannerTests
{
    private static readonly DateTimeOffset Day1 = new(2026, 12, 1, 0, 0, 0, TimeSpan.Zero);
    private readonly List<Channel> _channels = [];
    private readonly List<PlannableItem> _items = [];

    private long Channel(ChannelPriority priority = ChannelPriority.Normal)
    {
        _channels.Add(new Channel { Id = _channels.Count + 1, Name = $"K{_channels.Count + 1}", Priority = priority, CreatedAt = Day1 });
        return _channels.Count;
    }

    private long Add(long? channel, double strength, bool tip = false, bool showcase = false, bool sentence = true, int day = 0)
    {
        _items.Add(new PlannableItem
        {
            Id = _items.Count + 1, ChannelId = channel, Strength = strength, IsTip = tip, IsShowcase = showcase, HasSentence = sentence, FirstSeenAt = Day1.AddDays(day),
        });
        return _items.Count;
    }

    private EpisodePlan Plan(int maxTopics = 6, int chars = 6200, int showcaseSlots = 2, int maxBriefs = 3) =>
        EpisodePlanner.Plan(_items, _channels, maxTopics, chars, showcaseSlots, c => c.MaxBriefs ?? maxBriefs);

    private static long[] Deep(EpisodePlan plan) => [.. plan.Items.Where(i => i.Depth == TopicDepth.Deep).Select(i => i.Id)];

    private static long[] Briefs(EpisodePlan plan) => [.. plan.Items.Where(i => i.Depth == TopicDepth.Brief).Select(i => i.Id)];

    private static int Chars(EpisodePlan plan) =>
        (Deep(plan).Length * EpisodePlanner.CharsPerDeep) + (Briefs(plan).Length * EpisodePlanner.CharsPerBrief);

    [Fact]
    public void Kontingent_je_Wichtigkeit_auch_wenn_Plaetze_frei_bleiben()
    {
        var low = Channel(ChannelPriority.Low);
        var normal = Channel();
        var high = Channel(ChannelPriority.High);
        foreach (var channel in new[] { low, normal, high })
        {
            for (var i = 0; i < 4; i++)
            {
                Add(channel, 90 - i);
            }
        }

        var plan = Plan(showcaseSlots: 0);

        Assert.Equal([9, 10, 5], Deep(plan));
        Assert.Equal([9, 10, 11, 12, 5, 6, 7, 8, 1, 2, 3], plan.Items.Select(i => i.Id));
        Assert.Equal(Enumerable.Range(1, 11), plan.Items.Select(i => i.Position));
        Assert.Equal(9, Assert.Single(plan.Items, i => i.IsMain).Id);
        Assert.Empty(plan.MissingChannels);
    }

    [Fact]
    public void Acht_normale_Kanaele_kommen_alle_vor_und_passen_ins_Budget()
    {
        for (var c = 0; c < 8; c++)
        {
            var channel = Channel();
            for (var i = 0; i < 5; i++)
            {
                Add(channel, 90 - c - i);
            }
        }

        var plan = Plan();

        Assert.Equal(6, Deep(plan).Length);
        Assert.Equal(8, plan.Items.Select(i => i.ChannelId).Distinct().Count());
        Assert.True(Chars(plan) <= 6200);
        Assert.Equal([1, 2, 3, 4, 5, 6], plan.Items.Where(i => i.Depth == TopicDepth.Deep).Select(i => i.ChannelId!.Value));
    }

    [Fact]
    public void Zweiter_Platz_eines_wichtigen_Kanals_kommt_nach_dem_ersten_der_normalen()
    {
        var high = Channel(ChannelPriority.High);
        var normal = Channel();
        var a = Add(high, 95);
        var b = Add(high, 94);
        var c = Add(normal, 61);

        Assert.Equal([a, c], Deep(Plan(maxTopics: 2)));
        Assert.Equal([a, b, c], Deep(Plan(maxTopics: 3)));
    }

    [Fact]
    public void Tipps_zuerst_nach_Eingang_und_ohne_Kanal_in_eigenem_Block_am_Anfang()
    {
        var high = Channel(ChannelPriority.High);
        var item = Add(high, 99);
        var late = Add(null, 0, tip: true, day: 2);
        var early = Add(high, 10, tip: true, day: 1);

        Assert.Equal([late, early, item], Plan().Items.Select(i => i.Id));
        Assert.Equal([early], Deep(Plan(maxTopics: 1)));
        Assert.Equal(late, Assert.Single(Plan().Items, i => i.IsMain).Id);
    }

    [Fact]
    public void Tipp_und_Showcase_zaehlen_auf_das_Kontingent_ihres_Kanals()
    {
        var one = Channel();
        var two = Channel();
        var tip = Add(one, 10, tip: true);
        var other = Add(one, 95);
        var show = Add(two, 70, showcase: true);
        var better = Add(two, 90);

        var plan = Plan();

        Assert.Equal([tip, show], Deep(plan).Order());
        Assert.Equal([other, better], Briefs(plan).Order());
    }

    [Fact]
    public void Showcase_Plaetze_gelten_auch_fuer_weniger_wichtige_Kanaele()
    {
        var low = Channel(ChannelPriority.Low);
        var show = Add(low, 60, showcase: true);
        Add(low, 90);
        Add(low, 55, showcase: true);

        Assert.Equal([show], Deep(Plan(showcaseSlots: 1)));
        Assert.Empty(Deep(Plan(showcaseSlots: 0)));
    }

    [Fact]
    public void Kurzmeldung_nur_mit_Satz_bis_zur_Grenze_je_Kanal()
    {
        var one = Channel();
        var two = Channel();
        _channels[1] = _channels[1] with { MaxBriefs = 1 };
        for (var i = 0; i < 4; i++)
        {
            Add(one, 90 - i, sentence: i != 1);
            Add(two, 80 - i);
        }

        Assert.Equal([5, 7, 4], Briefs(Plan()));
        Assert.Equal([4], Briefs(Plan(maxBriefs: 0)));
    }

    [Fact]
    public void Bei_knappem_Platz_entfallen_zuerst_Kurzmeldungen_weniger_wichtiger_Kanaele()
    {
        var low = Channel(ChannelPriority.Low);
        var normal = Channel();
        var high = Channel(ChannelPriority.High);
        Add(low, 99);
        Add(normal, 90);
        Add(normal, 89);
        Add(high, 80);
        Add(high, 79);
        Add(high, 78);

        // 600 Zeichen bleiben neben drei vertieften: drei Kurzmeldungen passten, 40 % von 2400 erlauben sie auch.
        Assert.Equal([6, 3, 1], Briefs(Plan(chars: 2400, maxTopics: 3)));
        Assert.Equal([6, 3], Briefs(Plan(chars: 2200, maxTopics: 3)));
        var tight = Plan(chars: 2000, maxTopics: 3);
        Assert.Equal([6], Briefs(tight));
        Assert.Equal([low], tight.MissingChannels);
    }

    [Fact]
    public void Ohne_vertiefte_Meldungen_fuellen_Kurzmeldungen_das_Budget()
    {
        var low = Channel(ChannelPriority.Low);
        Add(low, 90);
        Add(low, 80);

        var plan = Plan(chars: 400);

        Assert.Equal([1, 2], Briefs(plan));
        Assert.DoesNotContain(plan.Items, i => i.IsMain);
    }

    [Theory]
    [InlineData(6, 10000, 6)]
    [InlineData(6, 1500, 2)]
    [InlineData(6, 599, 0)]
    [InlineData(-1, 5000, 0)]
    public void Plaetze_fuer_vertiefte(int maxTopics, int chars, int expected) => Assert.Equal(expected, EpisodePlanner.DeepLimit(maxTopics, chars));

    [Theory]
    [InlineData(6, 6200, 13)]
    [InlineData(1, 6200, 13)]
    [InlineData(2, 1200, 0)]
    [InlineData(0, 900, 5)]
    public void Plaetze_fuer_Kurzmeldungen(int deep, int chars, int expected) => Assert.Equal(expected, EpisodePlanner.BriefLimit(deep, chars));

    [Fact]
    public void Meldungen_unbekannter_Kanaele_zaehlen_nicht()
    {
        Add(77, 90);
        Add(null, 90);

        Assert.Empty(Plan().Items);
    }
}
