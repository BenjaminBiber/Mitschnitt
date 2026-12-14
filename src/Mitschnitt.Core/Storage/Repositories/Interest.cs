namespace Mitschnitt.Core.Storage.Repositories;

/// <summary>Zeile aus <c>interests</c> – ein Interessenthema.</summary>
public sealed record Interest
{
    /// <summary>ID; 0 vor dem Einfügen.</summary>
    public long Id { get; init; }

    /// <summary>Name, eindeutig.</summary>
    public required string Name { get; init; }

    /// <summary>Beschreibung.</summary>
    public string? Description { get; init; }

    /// <summary>Vorgegebene Kachel.</summary>
    public bool Predefined { get; init; }

    /// <summary>Ausgewählt.</summary>
    public bool Selected { get; init; }

    /// <summary>Themenbereich (Schlüssel aus <c>TopicAreas</c>, z. B. <c>ki</c>) oder null.</summary>
    public string? Area { get; init; }

    /// <summary>Gewicht 0,2–2,0.</summary>
    public double Weight { get; init; } = 1.0;
}
