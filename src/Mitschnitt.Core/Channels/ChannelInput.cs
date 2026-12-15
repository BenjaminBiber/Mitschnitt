namespace Mitschnitt.Core.Channels;

/// <summary>Änderbare Felder eines Kanals aus der Oberfläche; null bei den Zahlen heißt allgemeine Einstellung.</summary>
public sealed record ChannelInput
{
    /// <summary>Name.</summary>
    public string? Name { get; init; }

    /// <summary>Blickwinkel.</summary>
    public string? Perspective { get; init; }

    /// <summary>Mindestpunktzahl (0–100).</summary>
    public int? MinScore { get; init; }

    /// <summary>Aktualitätsfenster in Tagen (1–30).</summary>
    public int? FreshnessDays { get; init; }

    /// <summary>Höchstzahl der Meldungen im Überblick (1–50).</summary>
    public int? MaxOverviewItems { get; init; }

    /// <summary>Höchstzahl der Kurzmeldungen je Folge (0–10).</summary>
    public int? MaxBriefs { get; init; }

    /// <summary>Suchauftrag.</summary>
    public bool SearchEnabled { get; init; }
}
