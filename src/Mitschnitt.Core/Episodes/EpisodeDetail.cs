using System.Text.Json.Nodes;

namespace Mitschnitt.Core.Episodes;

/// <summary>Detailansicht einer Folge: Player, Hook, Themen, Skript, Lauf-Hinweise (contracts/ui-contract.md › Folgen).</summary>
public sealed record EpisodeDetail
{
    /// <summary>Kartendaten der Folge.</summary>
    public required EpisodeSummary Episode { get; init; }

    /// <summary>Skript <c>{dialogue:[{speaker, text}], closing?:[{text}]}</c>; unlesbar als leeres Objekt.</summary>
    public required JsonObject Script { get; init; }

    /// <summary>Themen nach Position.</summary>
    public required IReadOnlyList<EpisodeTopicView> Topics { get; init; }

    /// <summary>Hinweise zur Folge (z. B. Exportfehler) und zum Lauf.</summary>
    public required IReadOnlyList<string> Notes { get; init; }

    /// <summary>Kanäle, deren Meldungen diesmal keinen Platz fanden.</summary>
    public IReadOnlyList<string> MissingChannels { get; init; } = [];

    /// <summary>Kopie im Ausgabeordner oder null.</summary>
    public string? ExportPath { get; init; }

    /// <summary><c>EXPORTED</c>, <c>FAILED</c> oder null.</summary>
    public string? ExportStatus { get; init; }
}
