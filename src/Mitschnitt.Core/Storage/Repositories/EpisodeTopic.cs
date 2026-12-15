namespace Mitschnitt.Core.Storage.Repositories;

/// <summary>Zeile aus <c>episode_topics</c> – ein Themenbeitrag einer Folge.</summary>
public sealed record EpisodeTopic
{
    /// <summary>ID; 0 vor dem Einfügen.</summary>
    public long Id { get; init; }

    /// <summary>Folge.</summary>
    public required long EpisodeId { get; init; }

    /// <summary>Kandidat.</summary>
    public long? CandidateId { get; init; }

    /// <summary>Position in der Folge, eindeutig je Folge.</summary>
    public required int Position { get; init; }

    /// <summary>Hauptthema.</summary>
    public bool IsMain { get; init; }

    /// <summary>Projekt-Vorstellung.</summary>
    public bool IsShowcase { get; init; }

    /// <summary>Update zu einer früheren Folge.</summary>
    public bool IsUpdate { get; init; }

    /// <summary>Folge, zu der dies ein Update ist.</summary>
    public long? UpdateOfEpisodeId { get; init; }

    /// <summary>Aus einem Tipp.</summary>
    public bool IsTip { get; init; }

    /// <summary>Titel.</summary>
    public required string Title { get; init; }

    /// <summary>Zusammenfassung (3–6 Sätze).</summary>
    public required string Summary { get; init; }

    /// <summary>JSON <c>[{text, sourceUrl}]</c>, mindestens ein Eintrag.</summary>
    public required string Facts { get; init; }

    /// <summary>JSON <c>[{question, answer, sourceUrl}]</c>: belegter Hintergrund aus allgemeinen Quellen, höchstens 4.</summary>
    public string Background { get; init; } = "[]";

    /// <summary>JSON-Liste offener Fragen.</summary>
    public string OpenQuestions { get; init; } = "[]";

    /// <summary>JSON <c>[{type, url, label}]</c>, höchstens 4.</summary>
    public string Links { get; init; } = "[]";

    /// <summary>JSON-Liste aller Fundstellen.</summary>
    public string SourceUrls { get; init; } = "[]";

    /// <summary>Bild.</summary>
    public string? ImageUrl { get; init; }

    /// <summary>JSON-Vorschlag für ein Projekt.</summary>
    public string? Suggestion { get; init; }

    /// <summary>Kanal, zu dem der Beitrag gehört; null bei älteren Folgen, gelöschtem Kanal oder Tipp ohne Kanal.</summary>
    public long? ChannelId { get; init; }

    /// <summary>Name des Kanals zum Zeitpunkt der Folge; überlebt das Löschen des Kanals.</summary>
    public string? ChannelName { get; init; }

    /// <summary>Vertieft oder Kurzmeldung.</summary>
    public TopicDepth Depth { get; init; } = TopicDepth.Deep;
}
