using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using NewsPlug.Core.Storage.Repositories;

namespace NewsPlug.Core.Pipeline;

/// <summary>
/// Führt die Schritte eines Laufs in der Reihenfolge aus <see cref="PipelineSteps.Order"/> aus (research R10).
/// Schritte mit Checkpoint <c>DONE</c>/<c>SKIPPED</c> werden bei Fortsetzung übersprungen. Bei Abo-Limit oder fehlendem Netz
/// wird der Lauf <c>PAUSED</c> und nach der Wartezeit aus <see cref="RunPausePolicy"/> am Checkpoint fortgesetzt.
/// Wird der Aufruf abgebrochen (App-Ende), bleibt der Lauf aktiv und wird mit <see cref="ResumeAsync"/> fortgesetzt.
/// </summary>
public sealed class RunOrchestrator
{
    /// <summary>Grund an den Checkpoints, die nach einer Flaute übersprungen werden.</summary>
    public const string NothingReason = "Flaute: kein Thema gewählt";

    private readonly IReadOnlyList<IRunStep> _steps;
    private readonly RunRepository _runs;
    private readonly RunCheckpointStore _checkpoints;
    private readonly RunLock _lock;
    private readonly ProgressReporter _progress;
    private readonly RunPausePolicy _pausePolicy;
    private readonly TimeProvider _time;
    private readonly ILogger<RunOrchestrator> _logger;

    /// <summary>Erstellt den Orchestrator; <paramref name="steps"/> werden nach <see cref="PipelineSteps.Order"/> sortiert.</summary>
    /// <exception cref="ArgumentException">Unbekannter oder doppelter Schrittname.</exception>
    public RunOrchestrator(
        IEnumerable<IRunStep> steps,
        RunRepository runs,
        RunCheckpointStore checkpoints,
        RunLock runLock,
        ProgressReporter progress,
        RunPausePolicy? pausePolicy = null,
        TimeProvider? time = null,
        ILogger<RunOrchestrator>? logger = null)
    {
        ArgumentNullException.ThrowIfNull(steps);
        _steps = Order(steps);
        _runs = runs ?? throw new ArgumentNullException(nameof(runs));
        _checkpoints = checkpoints ?? throw new ArgumentNullException(nameof(checkpoints));
        _lock = runLock ?? throw new ArgumentNullException(nameof(runLock));
        _progress = progress ?? throw new ArgumentNullException(nameof(progress));
        _pausePolicy = pausePolicy ?? new RunPausePolicy();
        _time = time ?? TimeProvider.System;
        _logger = logger ?? NullLogger<RunOrchestrator>.Instance;
    }

    /// <summary>In diesem Prozess wird gerade ein Lauf ausgeführt.</summary>
    public bool IsBusy => _lock.IsHeld;

    /// <summary>Legt einen neuen Lauf an und führt ihn bis zum Ende aus, Pausen eingeschlossen.</summary>
    /// <returns><see cref="RunStartStatus.Busy"/>, wenn schon ein Lauf aktiv ist (im Prozess oder in der Datenbank).</returns>
    public async Task<RunStartResult> StartAsync(RunRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        using var lease = _lock.TryEnter();
        if (lease is null)
        {
            return RunStartResult.Busy(_runs.GetActive()?.Id);
        }

        var runId = _lock.TryAdd(new Run
        {
            Trigger = request.Trigger,
            ScheduledFor = request.ScheduledFor,
            CollectSince = request.CollectSince,
            StartedAt = _time.GetUtcNow(),
        });
        if (runId is null)
        {
            return RunStartResult.Busy(_runs.GetActive()?.Id);
        }

        _logger.LogInformation("Lauf {RunId} gestartet ({Trigger}).", runId, request.Trigger);
        var status = await ExecuteAsync(runId.Value, cancellationToken).ConfigureAwait(false);
        return RunStartResult.Completed(runId.Value, status);
    }

    /// <summary>Setzt den Lauf mit <c>RUNNING</c> oder <c>PAUSED</c> am letzten Checkpoint fort, z. B. beim App-Start.</summary>
    public async Task<RunStartResult> ResumeAsync(CancellationToken cancellationToken = default)
    {
        using var lease = _lock.TryEnter();
        if (lease is null)
        {
            return RunStartResult.Busy(_runs.GetActive()?.Id);
        }

        var active = _runs.GetActive();
        if (active is null)
        {
            return RunStartResult.NothingToResume;
        }

        _logger.LogInformation("Lauf {RunId} wird fortgesetzt ({Status}).", active.Id, active.Status);
        var status = await ExecuteAsync(active.Id, cancellationToken).ConfigureAwait(false);
        return RunStartResult.Completed(active.Id, status);
    }

    private static IReadOnlyList<IRunStep> Order(IEnumerable<IRunStep> steps)
    {
        var list = steps.ToList();
        var unknown = list.FirstOrDefault(s => !PipelineSteps.Order.Contains(s.Name));
        if (unknown is not null)
        {
            throw new ArgumentException($"Unbekannter Schritt „{unknown.Name}“.", nameof(steps));
        }

        if (list.Select(s => s.Name).Distinct(StringComparer.Ordinal).Count() != list.Count)
        {
            throw new ArgumentException("Jeder Schritt darf nur einmal vorkommen.", nameof(steps));
        }

        var positions = PipelineSteps.Order.Select((name, position) => (name, position)).ToDictionary(p => p.name, p => p.position);
        return [.. list.OrderBy(s => positions[s.Name])];
    }

    private async Task<RunStatus> ExecuteAsync(long runId, CancellationToken cancellationToken)
    {
        DateTimeOffset? offlineSince = null;
        while (true)
        {
            _runs.SetStatus(runId, RunStatus.Running);
            var run = _runs.Get(runId) ?? throw new InvalidOperationException($"Lauf {runId} fehlt.");
            var notes = new RunNotes(_runs, runId, run.Notes);
            try
            {
                var status = await RunStepsAsync(run, notes, cancellationToken).ConfigureAwait(false);
                return Finish(runId, status, null);
            }
            catch (RunBlockedException ex)
            {
                notes.Add(ex.Message);
                return Finish(runId, RunStatus.Blocked, ex.Message);
            }
            catch (RunPauseException ex)
            {
                var now = _time.GetUtcNow();
                offlineSince = ex.Reason == RunPauseReason.NoNetwork ? offlineSince ?? now : null;
                if (offlineSince is { } since && now - since >= _pausePolicy.NoNetworkMaxWait)
                {
                    const string message = "Seit drei Stunden kein Netz – der Lauf wird wie ein verpasster Termin behandelt.";
                    notes.Add(message);
                    return Finish(runId, RunStatus.Failed, message);
                }

                await PauseAsync(runId, ex, cancellationToken).ConfigureAwait(false);
            }
        }
    }

    private async Task<RunStatus> RunStepsAsync(Run run, RunNotes notes, CancellationToken cancellationToken)
    {
        for (var index = 0; index < _steps.Count; index++)
        {
            var step = _steps[index];
            if (RunCheckpointStore.IsCompleted(_checkpoints.Get(run.Id, step.Name)))
            {
                continue;
            }

            var checkpointId = _checkpoints.Start(run.Id, step.Name);
            Report(run.Id, RunStatus.Running, step.Name, RunStepStatus.Running);
            var context = new RunStepContext(run, step.Name, _checkpoints, notes, _runs, _progress);
            StepResult result;
            try
            {
                result = await step.ExecuteAsync(context, cancellationToken).ConfigureAwait(false);
            }
            catch (RunPauseException)
            {
                _checkpoints.PauseRunning(run.Id);
                throw;
            }
            catch (RunBlockedException ex)
            {
                _checkpoints.Finish(checkpointId, StepResult.Failed(ex.Message));
                throw;
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Schritt {Step} von Lauf {RunId} ist fehlgeschlagen.", step.Name, run.Id);
                result = StepResult.Failed(ex.Message);
            }

            _checkpoints.Finish(checkpointId, result);
            Report(run.Id, RunStatus.Running, step.Name, ToStepStatus(result.Kind), result.Message);
            if (result.Kind == StepResultKind.Failed)
            {
                notes.Add($"{step.Name}: {result.Message}");
                return RunStatus.Failed;
            }

            if (result.Kind == StepResultKind.Nothing)
            {
                foreach (var skipped in _steps.Skip(index + 1).Where(s => s.Name != PipelineSteps.Finalize))
                {
                    _checkpoints.Skip(run.Id, skipped.Name, NothingReason);
                }
            }
        }

        if (_checkpoints.List(run.Id).Any(c => c.Status == RunStepStatus.Skipped && c.Error == NothingReason))
        {
            return RunStatus.Nothing;
        }

        return notes.Items.Count > 0 ? RunStatus.Partial : RunStatus.Succeeded;
    }

    private async Task PauseAsync(long runId, RunPauseException pause, CancellationToken cancellationToken)
    {
        _runs.SetStatus(runId, RunStatus.Paused);
        var retryAfter = _pausePolicy.RetryAfter(pause.Reason);
        _logger.LogWarning("Lauf {RunId} angehalten ({Reason}), neuer Versuch in {RetryAfter}.", runId, pause.Reason, retryAfter);

        // Die Wartezeit läuft ab jetzt, bevor jemand über die Pause informiert wird.
        var delay = Task.Delay(retryAfter, _time, cancellationToken);
        Report(runId, RunStatus.Paused, null, null, pause.Message);
        await delay.ConfigureAwait(false);
    }

    private RunStatus Finish(long runId, RunStatus status, string? message)
    {
        _runs.SetStatus(runId, status, _time.GetUtcNow());
        _logger.LogInformation("Lauf {RunId} beendet: {Status}.", runId, status);
        Report(runId, status, null, null, message);
        return status;
    }

    private void Report(long runId, RunStatus runStatus, string? step, RunStepStatus? stepStatus, string? message = null) =>
        _progress.Report(new RunProgress
        {
            RunId = runId,
            RunStatus = runStatus,
            Step = step,
            StepStatus = stepStatus,
            Message = message,
        });

    private static RunStepStatus ToStepStatus(StepResultKind kind) => kind switch
    {
        StepResultKind.Skipped => RunStepStatus.Skipped,
        StepResultKind.Failed => RunStepStatus.Failed,
        _ => RunStepStatus.Done,
    };
}
