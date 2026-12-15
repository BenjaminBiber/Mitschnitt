namespace Mitschnitt.Core.Selection;

/// <summary>Meldung, wie sie der <see cref="EpisodePlanner"/> braucht.</summary>
public sealed record PlannableItem
{
    /// <summary>ID des Kandidaten.</summary>
    public required long Id { get; init; }

    /// <summary>Kanal, dem die Meldung in der Folge gehört; null nur bei einem Tipp ohne passenden Kanal.</summary>
    public long? ChannelId { get; init; }

    /// <summary>Rang im Kanal × Wichtigkeitsfaktor; vergleichbar zwischen Kanälen.</summary>
    public double Strength { get; init; }

    /// <summary>Tipp des Hörers: belegt die Plätze zuerst.</summary>
    public bool IsTip { get; init; }

    /// <summary>Projekt-Vorstellung: bekommt feste Plätze.</summary>
    public bool IsShowcase { get; init; }

    /// <summary>Es gibt einen belegten Satz; nur dann kann die Meldung Kurzmeldung werden.</summary>
    public bool HasSentence { get; init; }

    /// <summary>Erste Sichtung; entscheidet bei Gleichstand und ordnet die Tipps.</summary>
    public required DateTimeOffset FirstSeenAt { get; init; }
}
