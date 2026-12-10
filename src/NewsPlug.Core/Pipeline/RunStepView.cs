namespace NewsPlug.Core.Pipeline;

/// <summary>Checkpoint eines Laufs für <c>runs.get</c>.</summary>
public sealed record RunStepView
{
    /// <summary>Schritt aus <see cref="PipelineSteps"/>.</summary>
    public required string Step { get; init; }

    /// <summary>Teil des Schritts, leer für den ganzen Schritt.</summary>
    public required string ItemKey { get; init; }

    /// <summary>Zustand wie <c>run_steps.status</c>.</summary>
    public required string Status { get; init; }

    /// <summary>Verständliche Ursache eines Fehlers oder Grund fürs Überspringen.</summary>
    public string? Error { get; init; }

    /// <summary>Zahl der Versuche.</summary>
    public int Attempts { get; init; }

    /// <summary>Beginn.</summary>
    public DateTimeOffset? StartedAt { get; init; }

    /// <summary>Ende.</summary>
    public DateTimeOffset? FinishedAt { get; init; }
}
