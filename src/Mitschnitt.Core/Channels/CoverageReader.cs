using Mitschnitt.Core.Sources;
using Mitschnitt.Core.Storage.Repositories;

namespace Mitschnitt.Core.Channels;

/// <summary>
/// Abdeckung je Kanal: was jede Quelle in den letzten <see cref="Days"/> Tagen geliefert hat und wie viel davon zählt
/// (spec.md › FR-012, FR-013; specs/002-themenkanaele/research.md › K13).
/// </summary>
public sealed class CoverageReader(
    ChannelRepository channels,
    SourceRepository sources,
    SourceChannelRepository sourceChannels,
    CoverageRepository coverage,
    ChannelScopeFactory scopes,
    SourceBlockRepository? blocks = null,
    TimeProvider? time = null)
{
    /// <summary>Betrachteter Zeitraum in Tagen.</summary>
    public const int Days = 7;

    /// <summary>So viele Tage ohne Fundstück machen eine Quelle „still“.</summary>
    public const int SilentDays = 14;

    /// <summary>Erst ab so vielen eingeordneten Meldungen lässt sich Rauschen beurteilen.</summary>
    public const int NoisyFrom = 20;

    /// <summary>Anteil über der Schwelle, unter dem eine Quelle als „viel Rauschen“ gilt.</summary>
    public const double NoisyBelow = 0.05;

    private readonly TimeProvider _time = time ?? TimeProvider.System;

    /// <summary>Alle Kanäle mit ihren Quellen, die ergiebigsten zuerst.</summary>
    public CoverageView Get()
    {
        var now = _time.GetUtcNow();
        var all = channels.List();
        var assigned = sourceChannels.BySource();
        var scope = scopes.Create();
        var blocklist = SourceBlocklist.Load(blocks);
        var minScores = all.ToDictionary(c => c.Id, scope.MinScore);
        var lastFindings = coverage.LastFindingBySource();
        var entries = coverage.ListSince(now.AddDays(-Days));
        var bySource = entries.Where(e => e.SourceId is not null).ToLookup(e => e.SourceId!.Value);
        var bySearch = entries.Where(e => e.SourceId is null).ToLookup(e => e.SearchChannelId!.Value);
        bool Reaches(CoverageEntry e, long? channelId) =>
            e.ChannelId is { } id && (channelId is null || id == channelId) && minScores.TryGetValue(id, out var min) && e.Score >= min;
        var described = sources.List().Select(source => new
        {
            Source = source,
            ForAll = !assigned.ContainsKey(source.Id),
            Usable = source.Enabled && !blocklist.IsBlocked(source),
            Flags = Flags(source, blocklist.IsBlocked(source), lastFindings, now, IsNoisy(bySource[source.Id], e => Reaches(e, null))),
        }).ToList();

        return new CoverageView(Days,
        [
            .. all.Select(channel =>
            {
                var serving = described.Where(d => d.ForAll || assigned[d.Source.Id].Contains(channel.Id)).ToList();
                var rows = serving.Select(d => new CoverageRow
                {
                    SourceId = d.Source.Id,
                    Name = string.IsNullOrWhiteSpace(d.Source.Label) ? d.Source.Value : d.Source.Label,
                    Type = DbValue.FromEnum(d.Source.Type),
                    ForAll = d.ForAll,
                    Delivered = Count(bySource[d.Source.Id]),
                    AboveThreshold = Count(bySource[d.Source.Id].Where(e => Reaches(e, channel.Id))),
                    LastSuccessAt = d.Source.LastSuccessAt,
                    LastError = d.Source.LastError,
                    Flags = d.Flags,
                }).OrderByDescending(r => r.AboveThreshold).ThenByDescending(r => r.Delivered).ThenBy(r => r.Name, StringComparer.CurrentCultureIgnoreCase);
                return new ChannelCoverage(
                    channel.Id, channel.Name, channel.Active, Unsupplied: !channel.SearchEnabled && !serving.Any(d => d.Usable),
                    channel.SearchEnabled ? [Search(channel, bySearch[channel.Id].ToList(), e => Reaches(e, channel.Id)), .. rows] : [.. rows]);
            }),
        ]);
    }

    private static CoverageRow Search(Channel channel, List<CoverageEntry> entries, Func<CoverageEntry, bool> reaches) => new()
    {
        Name = "Suchauftrag",
        Delivered = Count(entries),
        AboveThreshold = Count(entries.Where(reaches)),
        LastSuccessAt = channel.SearchLastSuccessAt,
        LastError = channel.SearchLastError,
        Flags = [.. channel.SearchLastError is null ? Array.Empty<string>() : ["ERROR"], .. IsNoisy(entries, reaches) ? ["NOISY"] : Array.Empty<string>()],
    };

    private static List<string> Flags(
        Source source, bool blocked, IReadOnlyDictionary<long, DateTimeOffset> lastFindings, DateTimeOffset now, bool noisy)
    {
        // Was aus ist oder gesperrt, kann nichts liefern; „still“ oder „Fehler“ wäre dort kein Befund.
        if (blocked || !source.Enabled)
        {
            return [blocked ? "BLOCKED" : "OFF"];
        }

        var flags = new List<string>();
        if (source.LastError is not null)
        {
            flags.Add("ERROR");
        }

        var last = lastFindings.TryGetValue(source.Id, out var found) ? found : source.CreatedAt;
        if (last is { } at ? at < now.AddDays(-SilentDays) : source.LastFetchedAt is not null)
        {
            flags.Add("SILENT");
        }

        if (noisy)
        {
            flags.Add("NOISY");
        }

        return flags;
    }

    private static bool IsNoisy(IEnumerable<CoverageEntry> entries, Func<CoverageEntry, bool> reaches)
    {
        var scored = entries.Where(e => e.Scored).ToList();
        var total = Count(scored);
        return total >= NoisyFrom && Count(scored.Where(reaches)) < total * NoisyBelow;
    }

    private static int Count(IEnumerable<CoverageEntry> entries) => entries.Select(e => e.FindingId).Distinct().Count();
}
