using Mitschnitt.Core.Selection;
using Mitschnitt.Core.Storage.Repositories;

namespace Mitschnitt.Core.Overview;

/// <summary>Eine Meldung, die in ihrem Kanal zählt: über der Schwelle, frisch, nicht gesperrt, mit Rang.</summary>
public sealed record RankedItem
{
    /// <summary>Kanal.</summary>
    public required Channel Channel { get; init; }

    /// <summary>Meldung.</summary>
    public required Candidate Candidate { get; init; }

    /// <summary>Einordnung in diesen Kanal.</summary>
    public required ChannelItem Item { get; init; }

    /// <summary>Nicht gesperrte Fundstellen, Tipps zuletzt; mindestens eine.</summary>
    public required IReadOnlyList<Finding> Findings { get; init; }

    /// <summary>Gewicht und Hauptthema aus den Stichworten des Kanals.</summary>
    public required InterestAssignment Assignment { get; init; }

    /// <summary>Zahl unabhängiger Anbieter.</summary>
    public required int Providers { get; init; }

    /// <summary>Rang nach <see cref="ChannelRank"/>.</summary>
    public required double Rank { get; init; }

    /// <summary>Erscheinen der Meldung; ohne Datum null.</summary>
    public DateTimeOffset? PublishedAt { get; init; }

    /// <summary>Erste Sichtung.</summary>
    public required DateTimeOffset FirstSeenAt { get; init; }
}
