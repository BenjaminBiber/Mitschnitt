using Mitschnitt.Core.Storage.Repositories;

namespace Mitschnitt.Core.Channels;

/// <summary>Kanal für die Oberfläche (specs/002-themenkanaele/contracts/bridge.md).</summary>
public sealed record ChannelView
{
    /// <summary>ID.</summary>
    public required long Id { get; init; }

    /// <summary>Name.</summary>
    public required string Name { get; init; }

    /// <summary>Blickwinkel oder null.</summary>
    public string? Perspective { get; init; }

    /// <summary>Vorlage oder null.</summary>
    public string? TemplateKey { get; init; }

    /// <summary><c>LOW</c>, <c>NORMAL</c> oder <c>HIGH</c>.</summary>
    public required string Priority { get; init; }

    /// <summary>Aktiv.</summary>
    public required bool Active { get; init; }

    /// <summary>Eigene Mindestpunktzahl oder null.</summary>
    public int? MinScore { get; init; }

    /// <summary>Eigenes Aktualitätsfenster oder null.</summary>
    public int? FreshnessDays { get; init; }

    /// <summary>Eigene Höchstzahl im Überblick oder null.</summary>
    public int? MaxOverviewItems { get; init; }

    /// <summary>Eigene Höchstzahl der Kurzmeldungen oder null.</summary>
    public int? MaxBriefs { get; init; }

    /// <summary>Suchauftrag.</summary>
    public required bool SearchEnabled { get; init; }

    /// <summary>Eingeschaltete, nicht gesperrte Quellen, die für den Kanal liefern.</summary>
    public required int SourceCount { get; init; }

    /// <summary>Ausdrücklich zugeordnete Quellen.</summary>
    public required IReadOnlyList<long> AssignedSourceIds { get; init; }

    /// <summary>Quellen, die nur diesem Kanal zugeordnet sind; nach seinem Löschen gelten sie für alle.</summary>
    public required int SoleSourceCount { get; init; }

    /// <summary>Weder Quelle noch Suchauftrag.</summary>
    public required bool Unsupplied { get; init; }

    /// <summary>Quellenvorschläge für die gewählten Themen.</summary>
    public int SuggestTotal { get; init; }

    /// <summary>Davon noch nicht angelegt.</summary>
    public int SuggestMissing { get; init; }

    /// <summary>Überträgt einen Kanal; <paramref name="usableSources"/> sind die eingeschalteten, nicht gesperrten Quellen.</summary>
    public static ChannelView From(
        Channel channel, IReadOnlyCollection<Source> usableSources, IReadOnlyDictionary<long, IReadOnlyList<long>> assigned)
    {
        ArgumentNullException.ThrowIfNull(channel);
        ArgumentNullException.ThrowIfNull(usableSources);
        ArgumentNullException.ThrowIfNull(assigned);
        var count = usableSources.Count(s => !assigned.TryGetValue(s.Id, out var ids) || ids.Contains(channel.Id));
        return new ChannelView
        {
            Id = channel.Id,
            Name = channel.Name,
            Perspective = channel.Perspective,
            TemplateKey = channel.TemplateKey,
            Priority = DbValue.FromEnum(channel.Priority),
            Active = channel.Active,
            MinScore = channel.MinScore,
            FreshnessDays = channel.FreshnessDays,
            MaxOverviewItems = channel.MaxOverviewItems,
            MaxBriefs = channel.MaxBriefs,
            SearchEnabled = channel.SearchEnabled,
            SourceCount = count,
            AssignedSourceIds = [.. assigned.Where(a => a.Value.Contains(channel.Id)).Select(a => a.Key)],
            SoleSourceCount = assigned.Count(a => a.Value.Count == 1 && a.Value[0] == channel.Id),
            Unsupplied = count == 0 && !channel.SearchEnabled,
        };
    }
}
