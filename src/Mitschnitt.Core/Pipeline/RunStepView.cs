namespace Mitschnitt.Core.Pipeline;

/// <summary>Checkpoint eines Laufs für <c>runs.get</c>.</summary>
public sealed record RunStepView
{
    /// <summary>Schritt aus <see cref="PipelineSteps"/>.</summary>
    public required string Step { get; init; }

    /// <summary>Teil des Schritts, leer für den ganzen Schritt.</summary>
    public required string ItemKey { get; init; }

    /// <summary>Quelle hinter <see cref="ItemKey"/> <c>source:&lt;id&gt;</c>; null bei anderen Elementen und gelöschten Quellen.</summary>
    public RunStepSource? Source { get; init; }

    /// <summary>Themenkanal hinter <see cref="ItemKey"/> <c>channel:&lt;id&gt;</c> (Suchauftrag); sonst null.</summary>
    public string? Channel { get; init; }

    /// <summary>Zustand wie <c>run_steps.status</c>.</summary>
    public required string Status { get; init; }

    /// <summary>Verständliche Ursache eines Fehlers oder Grund fürs Überspringen.</summary>
    public string? Error { get; init; }

    /// <summary>Messwerte eines Elements, z. B. Zeichen, Dauer und Stimme eines vertonten Abschnitts (<see cref="SpeechChunkDetail"/>).</summary>
    public string? Detail { get; init; }

    /// <summary>Zahl der Versuche.</summary>
    public int Attempts { get; init; }

    /// <summary>Beginn.</summary>
    public DateTimeOffset? StartedAt { get; init; }

    /// <summary>Ende.</summary>
    public DateTimeOffset? FinishedAt { get; init; }
}
