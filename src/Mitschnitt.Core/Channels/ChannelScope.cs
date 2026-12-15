using Mitschnitt.Core.Selection;
using Mitschnitt.Core.Settings;
using Mitschnitt.Core.Sources;
using Mitschnitt.Core.Storage.Repositories;

namespace Mitschnitt.Core.Channels;

/// <summary>
/// Momentaufnahme, welche Meldung für welchen aktiven Kanal in Frage kommt: nach Quellenzuordnung, Suchauftrag, Sperrliste
/// und Aktualitätsfenster (specs/002-themenkanaele/research.md › K4, K8, K12). Tipps gelten für alle aktiven Kanäle.
/// </summary>
public sealed class ChannelScope
{
    /// <summary>Beginn der <c>external_id</c> von Fundstücken eines Suchauftrags.</summary>
    public const string SearchPrefix = "search:";

    private readonly IReadOnlyDictionary<long, IReadOnlyList<long>> _assigned;
    private readonly Dictionary<long, Source> _sources;
    private readonly SourceBlocklist _blocklist;
    private readonly AppSettings _settings;
    private readonly DateTimeOffset _now;

    /// <summary>Erstellt die Momentaufnahme zum Zeitpunkt <paramref name="now"/>.</summary>
    public ChannelScope(
        IEnumerable<Channel> channels,
        IReadOnlyDictionary<long, IReadOnlyList<long>> assigned,
        IEnumerable<Source> sources,
        SourceBlocklist blocklist,
        AppSettings settings,
        DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(channels);
        ArgumentNullException.ThrowIfNull(sources);
        Active = [.. channels.Where(c => c.Active)];
        _assigned = assigned ?? throw new ArgumentNullException(nameof(assigned));
        _sources = sources.ToDictionary(s => s.Id);
        _blocklist = blocklist ?? throw new ArgumentNullException(nameof(blocklist));
        _settings = settings ?? throw new ArgumentNullException(nameof(settings));
        _now = now;
    }

    /// <summary>Aktive Kanäle in Anzeigereihenfolge.</summary>
    public IReadOnlyList<Channel> Active { get; }

    /// <summary>Frühester Zeitpunkt, ab dem eine Meldung in irgendeinem aktiven Kanal noch frisch ist.</summary>
    public DateTimeOffset EarliestFresh => _now.AddDays(-MaxFreshnessDays(Active, _settings));

    /// <summary>Längstes Aktualitätsfenster der aktiven Kanäle in Tagen; ohne aktiven Kanal das allgemeine.</summary>
    public static int MaxFreshnessDays(IEnumerable<Channel> channels, AppSettings settings)
    {
        ArgumentNullException.ThrowIfNull(channels);
        ArgumentNullException.ThrowIfNull(settings);
        return channels.Where(c => c.Active).Select(c => c.FreshnessDays ?? settings.FreshnessDays).DefaultIfEmpty(settings.FreshnessDays).Max();
    }

    /// <summary>Aktualitätsfenster eines Kanals in Tagen.</summary>
    public int FreshnessDays(Channel channel)
    {
        ArgumentNullException.ThrowIfNull(channel);
        return channel.FreshnessDays ?? _settings.FreshnessDays;
    }

    /// <summary>Beginn des Aktualitätsfensters eines Kanals.</summary>
    public DateTimeOffset FreshSince(Channel channel) => _now.AddDays(-FreshnessDays(channel));

    /// <summary>Mindestpunktzahl eines Kanals.</summary>
    public int MinScore(Channel channel)
    {
        ArgumentNullException.ThrowIfNull(channel);
        return channel.MinScore ?? _settings.MinScore;
    }

    /// <summary>Die Quelle ist ausdrücklich Kanälen zugeordnet, gilt also nicht für alle.</summary>
    public bool IsAssigned(long sourceId) => _assigned.TryGetValue(sourceId, out var channels) && channels.Count > 0;

    /// <summary>Die Quelle liefert für diesen Kanal.</summary>
    public bool Serves(long sourceId, long channelId) => !IsAssigned(sourceId) || _assigned[sourceId].Contains(channelId);

    /// <summary>Die Quelle liefert für mindestens einen aktiven Kanal; ohne aktiven Kanal nie.</summary>
    public bool ServesAny(long sourceId) => Active.Any(c => Serves(sourceId, c.Id));

    /// <summary>Das Fundstück stammt von einer gesperrten Quelle oder Adresse.</summary>
    public bool IsBlocked(Finding finding)
    {
        ArgumentNullException.ThrowIfNull(finding);
        return !_blocklist.IsEmpty && _blocklist.Match(finding, finding.SourceId is { } id ? _sources.GetValueOrDefault(id) : null) is not null;
    }

    /// <summary>Das Fundstück ist für den Kanal bestimmt (ohne Blick auf Alter und Sperrliste).</summary>
    public bool BelongsTo(Finding finding, Channel channel)
    {
        ArgumentNullException.ThrowIfNull(finding);
        ArgumentNullException.ThrowIfNull(channel);
        if (finding.FetchPath == FetchPath.Tip)
        {
            return true;
        }

        if (finding.ChannelId is { } searched)
        {
            return searched == channel.Id;
        }

        // Suchauftrag eines gelöschten Kanals: gehört zu keinem mehr. Eine gelöschte Quelle gilt weiter für alle.
        return finding.SourceId is { } source
            ? Serves(source, channel.Id)
            : !finding.ExternalId.StartsWith(SearchPrefix, StringComparison.Ordinal);
    }

    /// <summary>Das Fundstück liegt im Fenster des Kanals; ohne Datum zählt die erste Sichtung, Tipps sind nie zu alt.</summary>
    public bool IsFresh(Finding finding, Channel channel)
    {
        ArgumentNullException.ThrowIfNull(finding);
        return finding.FetchPath == FetchPath.Tip
            || !FreshnessFilter.IsTooOld(finding.PublishedAt ?? finding.FirstSeenAt, _now, FreshnessDays(channel));
    }

    /// <summary>Aktive Kanäle, für die eine Meldung mit diesen Fundstücken eingeordnet wird.</summary>
    public IReadOnlyList<Channel> Allowed(IReadOnlyCollection<Finding> findings)
    {
        ArgumentNullException.ThrowIfNull(findings);
        var usable = findings.Where(f => !IsBlocked(f)).ToList();
        return [.. Active.Where(c => usable.Any(f => BelongsTo(f, c) && IsFresh(f, c)))];
    }
}
