using Mitschnitt.Core.Storage.Repositories;

namespace Mitschnitt.Core.Pipeline;

/// <summary>Checkpoints eines Laufs in <c>run_steps</c>; <c>item_key</c> <c>""</c> steht für den ganzen Schritt.</summary>
public sealed class RunCheckpointStore(RunStepRepository steps, TimeProvider? time = null)
{
    private readonly RunStepRepository _steps = steps ?? throw new ArgumentNullException(nameof(steps));
    private readonly TimeProvider _time = time ?? TimeProvider.System;

    /// <summary>Checkpoint oder null.</summary>
    public RunStep? Get(long runId, string step, string itemKey = "") => _steps.Get(runId, step, itemKey);

    /// <summary>Alle Checkpoints eines Laufs.</summary>
    public IReadOnlyList<RunStep> List(long runId) => _steps.ListByRun(runId);

    /// <summary>Der Checkpoint ist <c>DONE</c> oder <c>SKIPPED</c> und wird bei Fortsetzung nicht wiederholt.</summary>
    public static bool IsCompleted(RunStep? checkpoint) =>
        checkpoint?.Status is RunStepStatus.Done or RunStepStatus.Skipped;

    /// <summary>Markiert den Checkpoint als laufend und zählt den Versuch.</summary>
    /// <returns>ID des Checkpoints.</returns>
    public long Start(long runId, string step, string itemKey = "") => _steps.Start(runId, step, itemKey, _time.GetUtcNow());

    /// <summary>Schließt den Checkpoint gemäß <paramref name="result"/> ab; <see cref="StepResultKind.Nothing"/> gilt als erledigt.</summary>
    public void Finish(long checkpointId, StepResult result)
    {
        ArgumentNullException.ThrowIfNull(result);
        var status = result.Kind switch
        {
            StepResultKind.Skipped => RunStepStatus.Skipped,
            StepResultKind.Failed => RunStepStatus.Failed,
            _ => RunStepStatus.Done,
        };
        _steps.Finish(checkpointId, status, result.Output, result.Message, _time.GetUtcNow());
    }

    /// <summary>Legt einen übersprungenen Checkpoint an, ohne den Schritt auszuführen.</summary>
    public void Skip(long runId, string step, string reason) => Finish(Start(runId, step), StepResult.Skipped(reason));

    /// <summary>Hält alle laufenden Checkpoints des Laufs an.</summary>
    public int PauseRunning(long runId) => _steps.PauseRunning(runId);

    /// <summary>Schließt alle laufenden Checkpoints des Laufs mit Fehler ab.</summary>
    public int FailRunning(long runId, string error) => _steps.FailRunning(runId, error, _time.GetUtcNow());
}
