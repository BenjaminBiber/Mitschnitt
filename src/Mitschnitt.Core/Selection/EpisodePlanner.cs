using Mitschnitt.Core.Channels;
using Mitschnitt.Core.Storage.Repositories;

namespace Mitschnitt.Core.Selection;

/// <summary>
/// Baut eine Folge in Blöcken je Kanal auf (specs/002-themenkanaele/research.md › K15): zuerst die vertieften Meldungen nach
/// Tipps, Projekt-Plätzen und Kontingent je Kanal, dann Kurzmeldungen im restlichen Platz.
/// </summary>
public static class EpisodePlanner
{
    /// <summary>Platzbedarf einer vertieften Meldung in Zeichen.</summary>
    public const int CharsPerDeep = 600;

    /// <summary>Platzbedarf einer Kurzmeldung in Zeichen.</summary>
    public const int CharsPerBrief = 180;

    /// <summary>Höchstanteil der Kurzmeldungen am Budget, solange es vertiefte Meldungen gibt, in Prozent.</summary>
    public const int MaxBriefPercent = 40;

    /// <summary>Plätze für vertiefte Meldungen: <c>min(maxTopics, floor(zeichen / 600))</c>, mindestens 0.</summary>
    public static int DeepLimit(int maxTopics, int chars) => Math.Max(0, Math.Min(maxTopics, chars / CharsPerDeep));

    /// <summary>Plätze für Kurzmeldungen neben <paramref name="deep"/> vertieften Meldungen.</summary>
    public static int BriefLimit(int deep, int chars) =>
        Math.Max(0, (deep == 0 ? chars : Math.Min(chars - (deep * CharsPerDeep), chars * MaxBriefPercent / 100)) / CharsPerBrief);

    /// <summary>
    /// Plant die Folge. Meldungen eines Kanals, der nicht in <paramref name="channels"/> steht, zählen nicht;
    /// <paramref name="maxBriefs"/> ist die Grenze der Kurzmeldungen je Kanal.
    /// </summary>
    public static EpisodePlan Plan(
        IEnumerable<PlannableItem> items,
        IEnumerable<Channel> channels,
        int maxTopics,
        int chars,
        int showcaseSlots,
        Func<Channel, int> maxBriefs)
    {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(channels);
        ArgumentNullException.ThrowIfNull(maxBriefs);
        var known = channels.ToDictionary(c => c.Id);
        var all = items.Where(i => i.ChannelId is { } id ? known.ContainsKey(id) : i.IsTip).ToList();
        var ranked = all.Where(i => !i.IsTip).OrderByDescending(i => i.Strength).ThenBy(i => i.FirstSeenAt).ThenBy(i => i.Id).ToList();
        var limit = DeepLimit(maxTopics, chars);

        // Tipps werden zuletzt gestrichen: sie belegen die Plätze zuerst.
        var deep = all.Where(i => i.IsTip).OrderBy(i => i.FirstSeenAt).ThenBy(i => i.Id).Take(limit).ToList();
        deep.AddRange(ranked.Where(i => i.IsShowcase).Take(Math.Max(0, Math.Min(showcaseSlots, limit - deep.Count))));

        // Je Runde ein Platz je Kanal, damit der zweite eines wichtigen Kanals keinem normalen den ersten nimmt.
        var byStrength = ranked.GroupBy(i => i.ChannelId!.Value).Select(g => (Channel: known[g.Key], Items: g.ToList()))
            .OrderByDescending(g => g.Channel.Priority).ToList();
        for (var round = 1; round <= known.Values.Select(c => ChannelPriorities.DeepSlots(c.Priority)).DefaultIfEmpty(0).Max(); round++)
        {
            foreach (var (channel, own) in byStrength.Where(g => ChannelPriorities.DeepSlots(g.Channel.Priority) >= round))
            {
                if (deep.Count < limit && deep.Count(i => i.ChannelId == channel.Id) < round
                    && own.FirstOrDefault(i => !deep.Contains(i)) is { } next)
                {
                    deep.Add(next);
                }
            }
        }

        var briefs = Briefs(byStrength, deep, BriefLimit(deep.Count, chars), maxBriefs);
        return new EpisodePlan(Arrange(deep, briefs, known),
            [.. byStrength.Select(g => g.Channel.Id).Where(id => !deep.Concat(briefs).Any(i => i.ChannelId == id))]);
    }

    /// <summary>
    /// Kurzmeldungen: zuerst je eine für normale und wichtige Kanäle, die noch gar nicht vorkommen, dann reihum weitere der
    /// wichtigen, der normalen und zuletzt die der weniger wichtigen. So entfallen bei Platzmangel zuerst deren Meldungen.
    /// </summary>
    private static List<PlannableItem> Briefs(
        List<(Channel Channel, List<PlannableItem> Items)> channels, List<PlannableItem> deep, int limit, Func<Channel, int> maxBriefs)
    {
        var queues = channels.Select(c => (c.Channel,
            Items: new Queue<PlannableItem>(c.Items.Where(i => i.HasSentence && !deep.Contains(i)).Take(Math.Max(0, maxBriefs(c.Channel)))))).ToList();
        var briefs = new List<PlannableItem>();
        void Take(Queue<PlannableItem> queue)
        {
            if (briefs.Count < limit && queue.TryDequeue(out var item))
            {
                briefs.Add(item);
            }
        }

        foreach (var (channel, queue) in queues.Where(q => q.Channel.Priority != ChannelPriority.Low && !deep.Any(i => i.ChannelId == q.Channel.Id)))
        {
            Take(queue);
        }

        foreach (var group in queues.GroupBy(q => q.Channel.Priority).OrderByDescending(g => g.Key))
        {
            while (briefs.Count < limit && group.Any(q => q.Items.Count > 0))
            {
                foreach (var (_, queue) in group)
                {
                    Take(queue);
                }
            }
        }

        return briefs;
    }

    /// <summary>
    /// Reihenfolge: Tipps ohne Kanal, dann die Kanäle nach Wichtigkeit, solche mit vertiefter Meldung und stärkster Meldung
    /// zuerst; je Block Tipps, vertiefte, Kurzmeldungen. Das Hauptthema ist die erste vertiefte Meldung.
    /// </summary>
    private static List<PlannedItem> Arrange(List<PlannableItem> deep, List<PlannableItem> briefs, Dictionary<long, Channel> known)
    {
        var blocks = deep.Concat(briefs).GroupBy(i => i.ChannelId)
            .OrderBy(b => b.Key is not null)
            .ThenByDescending(b => b.Key is { } id ? known[id].Priority : default)
            .ThenByDescending(b => b.Any(deep.Contains))
            .ThenByDescending(b => b.Max(i => i.Strength));
        var result = new List<PlannedItem>();
        foreach (var item in blocks.SelectMany(b =>
            b.OrderByDescending(deep.Contains).ThenByDescending(i => i.IsTip).ThenByDescending(i => i.Strength).ThenBy(i => i.FirstSeenAt)))
        {
            var depth = deep.Contains(item) ? TopicDepth.Deep : TopicDepth.Brief;
            result.Add(new PlannedItem(item.Id, item.ChannelId, depth,
                IsMain: depth == TopicDepth.Deep && !result.Any(r => r.IsMain), Position: result.Count + 1));
        }

        return result;
    }
}
