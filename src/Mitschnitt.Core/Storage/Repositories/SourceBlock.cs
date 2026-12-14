namespace Mitschnitt.Core.Storage.Repositories;

/// <summary>Zeile aus <c>source_blocks</c> – eine Sperre.</summary>
public sealed record SourceBlock
{
    /// <summary>ID; 0 vor dem Einfügen.</summary>
    public long Id { get; init; }

    /// <summary>Art der Sperre.</summary>
    public required SourceBlockKind Kind { get; init; }

    /// <summary>Normalisierter Wert, z. B. <c>beispiel.de</c>, <c>simonw</c>, <c>localllama</c>.</summary>
    public required string Value { get; init; }

    /// <summary>Angelegt.</summary>
    public required DateTimeOffset CreatedAt { get; init; }
}
