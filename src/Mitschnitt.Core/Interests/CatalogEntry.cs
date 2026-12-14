using Mitschnitt.Core.Storage.Repositories;

namespace Mitschnitt.Core.Interests;

/// <summary>Eine vorgeschlagene Quelle aus <c>source-catalog.json</c> (data-model.md › Katalogeintrag).</summary>
public sealed record CatalogEntry
{
    /// <summary>Themenbereich, z. B. <c>agrar</c>.</summary>
    public required string Area { get; init; }

    /// <summary>Zugeordnete Kacheln; leer heißt allgemeine Quelle des Bereichs.</summary>
    public required IReadOnlyList<string> Tiles { get; init; }

    /// <summary>Quellenart.</summary>
    public required SourceType Type { get; init; }

    /// <summary>Wert, wie <see cref="Sources.SourceValidator.NormalizeValue"/> ihn liefert.</summary>
    public required string Value { get; init; }

    /// <summary>Anzeigename.</summary>
    public required string Label { get; init; }

    /// <summary>Frei, teilweise Bezahlschranke oder kostenpflichtig.</summary>
    public required SourceAccess Access { get; init; }

    /// <summary>Kurze Begründung für die Oberfläche.</summary>
    public required string Reason { get; init; }

    /// <summary>Fundstücke werden als Showcase-Kandidat markiert.</summary>
    public bool Showcase { get; init; }

    /// <summary>Adresse wurde vor der Aufnahme abgerufen; <c>false</c> zeigt die Oberfläche als „ungeprüft“.</summary>
    public bool Checked { get; init; }

    /// <summary>Allgemeine Quelle des Bereichs (keine Kachel).</summary>
    public bool IsGeneral => Tiles.Count == 0;
}
