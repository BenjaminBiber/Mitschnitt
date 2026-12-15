using Mitschnitt.Core.Storage.Repositories;

namespace Mitschnitt.Core.Pipeline;

/// <summary>
/// Ein Schritt eines Laufs (contracts/pipeline-schritte.md). Der <see cref="RunOrchestrator"/> führt ihn nur aus, wenn sein
/// Checkpoint weder <c>DONE</c> noch <c>SKIPPED</c> ist. Abo-Limit und fehlendes Netz meldet der Schritt mit
/// <see cref="RunPauseException"/>, eine nicht nutzbare Claude-Installation mit <see cref="RunBlockedException"/>.
/// </summary>
public interface IRunStep
{
    /// <summary>Name aus <see cref="PipelineSteps"/>.</summary>
    string Name { get; }

    /// <summary>Der Schritt gehört zu dieser Laufart; ohne eigene Angabe nur zur Podcast-Folge.</summary>
    bool AppliesTo(RunKind kind) => kind == RunKind.Podcast;

    /// <summary>Führt den Schritt aus; Teilmengen laufen über <see cref="RunStepContext.RunItemAsync"/>.</summary>
    Task<StepResult> ExecuteAsync(RunStepContext context, CancellationToken cancellationToken);
}
