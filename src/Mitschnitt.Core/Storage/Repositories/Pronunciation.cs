namespace Mitschnitt.Core.Storage.Repositories;

/// <summary>Zeile aus <c>pronunciations</c> – Aussprache eines Begriffs.</summary>
public sealed record Pronunciation
{
    /// <summary>ID; 0 vor dem Einfügen.</summary>
    public long Id { get; init; }

    /// <summary>Begriff, eindeutig mit Groß-/Kleinschreibung.</summary>
    public required string Term { get; init; }

    /// <summary>Gesprochene Form.</summary>
    public required string Spoken { get; init; }

    /// <summary>Eingeschaltet.</summary>
    public bool Enabled { get; init; } = true;
}
