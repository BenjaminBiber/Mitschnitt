namespace Mitschnitt.Core.Storage.Repositories;

/// <summary>Zeile aus <c>projects</c> – ein lokales Projekt des Nutzers.</summary>
public sealed record Project
{
    /// <summary>ID; 0 vor dem Einfügen.</summary>
    public long Id { get; init; }

    /// <summary>Name.</summary>
    public required string Name { get; init; }

    /// <summary>Absoluter lokaler Ordner, eindeutig.</summary>
    public required string Path { get; init; }

    /// <summary>Eingeschaltet.</summary>
    public bool Enabled { get; init; } = true;

    /// <summary>JSON-Steckbrief, höchstens 6.000 Zeichen.</summary>
    public string? Brief { get; init; }

    /// <summary>Notizen des Nutzers; bleiben bei Aktualisierung.</summary>
    public string? Notes { get; init; }

    /// <summary>Zustand des Steckbriefs.</summary>
    public BriefStatus BriefStatus { get; init; } = BriefStatus.Pending;

    /// <summary>Letzte Aktualisierung des Steckbriefs.</summary>
    public DateTimeOffset? BriefUpdatedAt { get; init; }

    /// <summary>Hash des Lese-Schnappschusses.</summary>
    public string? SnapshotHash { get; init; }
}
