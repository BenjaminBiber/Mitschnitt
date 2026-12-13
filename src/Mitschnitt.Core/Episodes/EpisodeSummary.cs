namespace Mitschnitt.Core.Episodes;

/// <summary>Karte einer Folge in der Liste (contracts/ui-contract.md › Folgen).</summary>
public sealed record EpisodeSummary
{
    /// <summary>Folge.</summary>
    public required long Id { get; init; }

    /// <summary>Lauf, aus dem die Folge stammt.</summary>
    public required long RunId { get; init; }

    /// <summary><c>FULL</c>, <c>SHORT</c> oder <c>NOTHING</c>.</summary>
    public required string Kind { get; init; }

    /// <summary>Titel.</summary>
    public required string Title { get; init; }

    /// <summary>Aufhänger.</summary>
    public required string Hook { get; init; }

    /// <summary>Erstellt.</summary>
    public required DateTimeOffset CreatedAt { get; init; }

    /// <summary>Dauer in Sekunden, falls Audio vorhanden.</summary>
    public int? DurationSeconds { get; init; }

    /// <summary>Zahl der Themen.</summary>
    public required int TopicCount { get; init; }

    /// <summary>Flaute: diesmal nichts Berichtenswertes.</summary>
    public required bool IsNothing { get; init; }

    /// <summary>Mit der Windows-Ersatzstimme vertont.</summary>
    public required bool UsesFallbackVoice { get; init; }

    /// <summary>Audio unter <c>https://media.mitschnitt.invalid/</c> oder null.</summary>
    public string? AudioUrl { get; init; }
}
