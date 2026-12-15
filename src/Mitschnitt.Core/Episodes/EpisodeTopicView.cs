using System.Text.Json.Nodes;

namespace Mitschnitt.Core.Episodes;

/// <summary>Themenbeitrag in der Detailansicht einer Folge; JSON-Felder aus data-model.md › episode_topics, unlesbare als leer.</summary>
public sealed record EpisodeTopicView
{
    /// <summary>Themenbeitrag (Ziel von <c>ratings.set</c>).</summary>
    public required long Id { get; init; }

    /// <summary>Position in der Folge.</summary>
    public required int Position { get; init; }

    /// <summary>Titel.</summary>
    public required string Title { get; init; }

    /// <summary>Zusammenfassung.</summary>
    public required string Summary { get; init; }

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

    /// <summary>Vorschaubild oder null.</summary>
    public string? ImageUrl { get; init; }

    /// <summary>Belege <c>[{text, sourceUrl}]</c>.</summary>
    public required JsonArray Facts { get; init; }

    /// <summary>Hintergrund <c>[{question, answer, sourceUrl}]</c>; bei älteren Folgen leer.</summary>
    public JsonArray Background { get; init; } = new();

    /// <summary>Offene Fragen.</summary>
    public required JsonArray OpenQuestions { get; init; }

    /// <summary>Ressourcenlinks <c>[{type, url, label}]</c>.</summary>
    public required JsonArray Links { get; init; }

    /// <summary>Alle Fundstellen.</summary>
    public required JsonArray SourceUrls { get; init; }

    /// <summary>Einsatzvorschlag <c>{projectId, projectName, area, idea, benefit}</c> oder null.</summary>
    public JsonObject? Suggestion { get; init; }

    /// <summary>Bewertung <c>UP</c>, <c>DOWN</c> oder null.</summary>
    public string? Rating { get; init; }

    /// <summary>Grund des Hörers zu einem Daumen runter oder null.</summary>
    public string? RatingReason { get; init; }

    /// <summary>Themenkanal; null bei älteren Folgen, gelöschtem Kanal oder Tipp ohne Kanal.</summary>
    public long? ChannelId { get; init; }

    /// <summary>Name des Kanals zum Zeitpunkt der Folge; null bei älteren Folgen und Tipps ohne Kanal.</summary>
    public string? ChannelName { get; init; }

    /// <summary><c>DEEP</c> (vertieft) oder <c>BRIEF</c> (Kurzmeldung).</summary>
    public string Depth { get; init; } = "DEEP";
}
