namespace Mitschnitt.Core.Storage.Repositories;

/// <summary>Zeile aus <c>channels</c> – ein Themenkanal des Hörers.</summary>
public sealed record Channel
{
    /// <summary>ID; 0 vor dem Einfügen.</summary>
    public long Id { get; init; }

    /// <summary>Name, eindeutig ohne Beachtung der Groß-/Kleinschreibung.</summary>
    public required string Name { get; init; }

    /// <summary>Blickwinkel: was am Thema zählt und was nicht.</summary>
    public string? Perspective { get; init; }

    /// <summary>Schlüssel der Vorlage aus <c>TopicAreas</c> oder null bei einem freien Kanal.</summary>
    public string? TemplateKey { get; init; }

    /// <summary>Wichtigkeit.</summary>
    public ChannelPriority Priority { get; init; } = ChannelPriority.Normal;

    /// <summary>Aktiv; pausierte Kanäle werden nicht eingeordnet und fehlen in der Folge.</summary>
    public bool Active { get; init; } = true;

    /// <summary>Anzeigereihenfolge.</summary>
    public int Position { get; init; }

    /// <summary>Eigene Mindestpunktzahl (0–100) oder null für die allgemeine.</summary>
    public int? MinScore { get; init; }

    /// <summary>Eigenes Aktualitätsfenster in Tagen (1–30) oder null für das allgemeine.</summary>
    public int? FreshnessDays { get; init; }

    /// <summary>Eigene Höchstzahl der Meldungen im Überblick (1–50) oder null für die allgemeine.</summary>
    public int? MaxOverviewItems { get; init; }

    /// <summary>Eigene Höchstzahl der Kurzmeldungen je Folge (0–10) oder null für die allgemeine.</summary>
    public int? MaxBriefs { get; init; }

    /// <summary>Suchauftrag: im Podcast-Lauf eine Websuche zum Kanal.</summary>
    public bool SearchEnabled { get; init; }

    /// <summary>Letzter erfolgreicher Suchauftrag.</summary>
    public DateTimeOffset? SearchLastSuccessAt { get; init; }

    /// <summary>Fehler des letzten Suchauftrags oder null.</summary>
    public string? SearchLastError { get; init; }

    /// <summary>Angelegt.</summary>
    public required DateTimeOffset CreatedAt { get; init; }
}
