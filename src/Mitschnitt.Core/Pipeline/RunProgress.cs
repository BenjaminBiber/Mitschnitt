using Mitschnitt.Core.Storage.Repositories;

namespace Mitschnitt.Core.Pipeline;

/// <summary>Fortschritt eines Laufs; Grundlage der Ereignisse <c>run.progress</c> und <c>run.finished</c> (contracts/webview-bridge.md).</summary>
public sealed record RunProgress
{
    /// <summary>Lauf.</summary>
    public required long RunId { get; init; }

    /// <summary>Laufart.</summary>
    public RunKind Kind { get; init; } = RunKind.Podcast;

    /// <summary>Zustand des Laufs.</summary>
    public required RunStatus RunStatus { get; init; }

    /// <summary>Aktueller Schritt oder null nach dem Ende.</summary>
    public string? Step { get; init; }

    /// <summary>Teilfortschritt wie <c>3/6</c>.</summary>
    public string? Item { get; init; }

    /// <summary>Zustand des Schritts.</summary>
    public RunStepStatus? StepStatus { get; init; }

    /// <summary>Verständlicher Hinweis, z. B. Grund einer Pause.</summary>
    public string? Message { get; init; }

    /// <summary>Lauf ist beendet.</summary>
    public bool IsFinished => RunStatus is not (RunStatus.Running or RunStatus.Paused);
}
