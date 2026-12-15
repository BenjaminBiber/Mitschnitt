namespace Mitschnitt.Core.Storage.Repositories;

/// <summary>Zeile aus <c>interests</c> – ein Stichwort eines Kanals.</summary>
public sealed record Interest
{
    /// <summary>ID; 0 vor dem Einfügen.</summary>
    public long Id { get; init; }

    /// <summary>Name, eindeutig je Kanal.</summary>
    public required string Name { get; init; }

    /// <summary>Beschreibung.</summary>
    public string? Description { get; init; }

    /// <summary>Vorgegebene Kachel.</summary>
    public bool Predefined { get; init; }

    /// <summary>Ausgewählt.</summary>
    public bool Selected { get; init; }

    /// <summary>Kanal.</summary>
    public required long ChannelId { get; init; }

    /// <summary>Gewicht 0,2–2,0.</summary>
    public double Weight { get; init; } = 1.0;
}
