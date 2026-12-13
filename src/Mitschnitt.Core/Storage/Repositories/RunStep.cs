namespace Mitschnitt.Core.Storage.Repositories;

/// <summary>Zeile aus <c>run_steps</c> – ein Checkpoint eines Laufs.</summary>
public sealed record RunStep
{
    /// <summary>ID; 0 vor dem Einfügen.</summary>
    public long Id { get; init; }

    /// <summary>Lauf.</summary>
    public required long RunId { get; init; }

    /// <summary>Schritt.</summary>
    public required string Step { get; init; }

    /// <summary>Teil des Schritts, z. B. <c>source:12</c>; leer für den ganzen Schritt.</summary>
    public string ItemKey { get; init; } = "";

    /// <summary>Zustand.</summary>
    public RunStepStatus Status { get; init; } = RunStepStatus.Pending;

    /// <summary>JSON-Ergebnis zur Wiederverwendung bei Fortsetzung.</summary>
    public string? Output { get; init; }

    /// <summary>Verständliche Ursache eines Fehlers.</summary>
    public string? Error { get; init; }

    /// <summary>Zahl der Versuche.</summary>
    public int Attempts { get; init; }

    /// <summary>Beginn.</summary>
    public DateTimeOffset? StartedAt { get; init; }

    /// <summary>Ende.</summary>
    public DateTimeOffset? FinishedAt { get; init; }
}
