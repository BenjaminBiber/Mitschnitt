using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Mitschnitt.Core.Abstractions;
using Mitschnitt.Core.Claude;
using Mitschnitt.Core.Storage.Repositories;

namespace Mitschnitt.Core.Pipeline;

/// <summary>
/// Führt die Schritte eines Laufs in der Reihenfolge aus <see cref="PipelineSteps.Order"/> aus (research R10).
/// Schritte mit Checkpoint <c>DONE</c>/<c>SKIPPED</c> werden bei Fortsetzung übersprungen. Bei Abo-Limit oder fehlendem Netz
/// wird der Lauf <c>PAUSED</c> und nach der Wartezeit aus <see cref="RunPausePolicy"/> am Checkpoint fortgesetzt.
/// Wird der Aufruf abgebrochen (App-Ende), bleibt der Lauf aktiv und wird mit <see cref="ResumeAsync"/> fortgesetzt.
/// Abbruch, Blockade und Pause werden benachrichtigt (contracts/ui-contract.md › Benachrichtigungen); <see cref="RetryNow"/>
/// beendet eine Pause vorzeitig. Überblicks-Läufe pausieren und benachrichtigen nie: Sie enden am Abo-Limit <c>PARTIAL</c>, ohne
/// Netz <c>FAILED</c> (specs/002-themenkanaele/research.md › K9). Während die Schritte laufen, hält der Orchestrator das <see cref="ClaudeCallGate"/>, damit
/// Steckbrief-Aktualisierungen nicht parallel zu den Claude-Aufrufen des Laufs laufen; in einer Pause ist es frei.
/// </summary>
public sealed class RunOrchestrator
{
    /// <summary>Grund an den Checkpoints, die nach einer Flaute übersprungen werden.</summary>
    public const string NothingReason = "Flaute: kein Thema gewählt";

    /// <summary>Hinweis, wenn ein Überblicks-Lauf am Abo-Limit endet.</summary>
    public const string OverviewLimitNote =
        "Nutzungslimit des Claude-Abos erreicht – der Überblick ist unvollständig, der nächste Lauf ordnet den Rest ein.";

    /// <summary>Hinweis, wenn ein Überblicks-Lauf ohne Netz endet.</summary>
    public const string OverviewOfflineNote = "Kein Netz – der Überblick wurde nicht aktualisiert.";

    private readonly IReadOnlyList<IRunStep> _steps;
    private readonly RunRepository _runs;
    private readonly RunCheckpointStore _checkpoints;
    private readonly RunLock _lock;
    private readonly ProgressReporter _progress;
    private readonly RunPausePolicy _pausePolicy;
    private readonly TimeProvider _time;
    private readonly ILogger<RunOrchestrator> _logger;
    private readonly INotifier? _notifier;
    private readonly ClaudeCallGate? _claudeGate;
    private readonly Lock _wakeGate = new();
    private CancellationTokenSource? _wake;
    private RunPauseReason? _pausedFor;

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
        ILogger<RunOrchestrator>? logger = null,
        INotifier? notifier = null,
        ClaudeCallGate? claudeGate = null)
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
        _notifier = notifier;
        _claudeGate = claudeGate;
    }

    /// <summary>In diesem Prozess wird gerade ein Lauf ausgeführt.</summary>
    public bool IsBusy => _lock.IsHeld;

    /// <summary>
    /// Beendet die Wartezeit eines angehaltenen Laufs, damit er sofort einen neuen Versuch macht („Lauf erneut anstoßen“,
    /// Netz wieder da).
    /// </summary>
    /// <param name="reason">Nur eine Pause aus diesem Grund beenden; null für jede.</param>
    /// <returns>true, wenn in diesem Prozess ein Lauf pausiert war und jetzt fortgesetzt wird.</returns>
    public bool RetryNow(RunPauseReason? reason = null)
    {
        lock (_wakeGate)
        {
            if (_wake is null || (reason is not null && reason != _pausedFor))
            {
                return false;
            }

            _wake.Cancel();
            _wake = null;
            return true;
        }
    }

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
            Kind = request.Kind,
            Trigger = request.Trigger,
            ScheduledFor = request.ScheduledFor,
            CollectSince = request.CollectSince,
            StartedAt = _time.GetUtcNow(),
        });
        if (runId is null)
        {
            return RunStartResult.Busy(_runs.GetActive()?.Id);
        }

        _logger.LogInformation("Lauf {RunId} gestartet ({Kind}, {Trigger}).", runId, request.Kind, request.Trigger);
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
        RunPauseReason? notifiedPause = null;
        while (true)
        {
            _runs.SetStatus(runId, RunStatus.Running);
            var run = _runs.Get(runId) ?? throw new InvalidOperationException($"Lauf {runId} fehlt.");
            var notes = new RunNotes(_runs, runId, run.Notes);
            try
            {
                RunStatus status;
                string? failedStep;
                string? failure;
                using (_claudeGate is null ? null : await _claudeGate.EnterAsync(cancellationToken).ConfigureAwait(false))
                {
                    // Kommt der Lauf nach einer Pause weiter, wird eine spätere Pause wieder gemeldet.
                    (status, failedStep, failure) = await RunStepsAsync(run, notes, () => notifiedPause = null, cancellationToken)
                        .ConfigureAwait(false);
                }

                var finalStatus = Finish(run, status, failure);
                if (status == RunStatus.Failed)
                {
                    Notify(run, RunNotifications.Failed(runId, failedStep, failure ?? "unbekannte Ursache"));
                }

                return finalStatus;
            }
            catch (RunBlockedException ex)
            {
                notes.Add(ex.Message);
                var status = Finish(run, RunStatus.Blocked, ex.Message);
                Notify(run, RunNotifications.Blocked(runId, ex.Message, ex.LoginRequired, _runs.Get(runId)?.ClaudeProfile));
                return status;
            }
            catch (RunPauseException ex) when (run.Kind == RunKind.Overview)
            {
                var message = OverviewNote(ex.Reason);
                notes.Add(message);
                return Finish(run, ex.Reason == RunPauseReason.UsageLimit ? RunStatus.Partial : RunStatus.Failed, message);
            }
            catch (RunPauseException ex)
            {
                var now = _time.GetUtcNow();
                offlineSince = ex.Reason == RunPauseReason.NoNetwork ? offlineSince ?? now : null;
                if (offlineSince is { } since && now - since >= _pausePolicy.NoNetworkMaxWait)
                {
                    const string message = "Seit drei Stunden kein Netz – der Lauf wird wie ein verpasster Termin behandelt.";
                    notes.Add(message);
                    var status = Finish(run, RunStatus.Failed, message);
                    Notify(run, RunNotifications.Failed(runId, null, message));
                    return status;
                }

                // Je Pause eine Meldung, nicht bei jedem neuen Versuch.
                var notify = notifiedPause != ex.Reason;
                notifiedPause = ex.Reason;
                await PauseAsync(run, ex, notify, cancellationToken).ConfigureAwait(false);
            }
        }
    }

    private async Task<(RunStatus Status, string? FailedStep, string? Failure)> RunStepsAsync(
        Run run, RunNotes notes, Action stepDone, CancellationToken cancellationToken)
    {
        var steps = _steps.Where(s => s.AppliesTo(run.Kind)).ToList();
        for (var index = 0; index < steps.Count; index++)
        {
            var step = steps[index];
            if (RunCheckpointStore.IsCompleted(_checkpoints.Get(run.Id, step.Name)))
            {
                continue;
            }

            var checkpointId = _checkpoints.Start(run.Id, step.Name);
            Report(run, RunStatus.Running, step.Name, RunStepStatus.Running);
            var context = new RunStepContext(run, step.Name, _checkpoints, notes, _runs, _progress);
            StepResult result;
            try
            {
                result = await step.ExecuteAsync(context, cancellationToken).ConfigureAwait(false);
            }
            catch (RunPauseException ex)
            {
                if (run.Kind == RunKind.Overview)
                {
                    _checkpoints.FailRunning(run.Id, OverviewNote(ex.Reason));
                }
                else
                {
                    _checkpoints.PauseRunning(run.Id);
                }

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
            Report(run, RunStatus.Running, step.Name, ToStepStatus(result.Kind), result.Message);
            if (result.Kind == StepResultKind.Failed)
            {
                notes.Add($"{step.Name}: {result.Message}");
                return (RunStatus.Failed, step.Name, result.Message);
            }

            stepDone();

            if (result.Kind == StepResultKind.Nothing)
            {
                foreach (var skipped in steps.Skip(index + 1).Where(s => s.Name != PipelineSteps.Finalize))
                {
                    _checkpoints.Skip(run.Id, skipped.Name, NothingReason);
                }
            }
        }

        if (_checkpoints.List(run.Id).Any(c => c.Status == RunStepStatus.Skipped && c.Error == NothingReason))
        {
            return (RunStatus.Nothing, null, null);
        }

        return (notes.Items.Count > 0 ? RunStatus.Partial : RunStatus.Succeeded, null, null);
    }

    private static string OverviewNote(RunPauseReason reason) =>
        reason == RunPauseReason.UsageLimit ? OverviewLimitNote : OverviewOfflineNote;

    private async Task PauseAsync(Run run, RunPauseException pause, bool notify, CancellationToken cancellationToken)
    {
        var runId = run.Id;
        _runs.SetStatus(runId, RunStatus.Paused);
        var retryAfter = _pausePolicy.RetryAfter(pause.Reason);
        _logger.LogWarning("Lauf {RunId} angehalten ({Reason}), neuer Versuch in {RetryAfter}.", runId, pause.Reason, retryAfter);

        using var wake = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        lock (_wakeGate)
        {
            _wake = wake;
            _pausedFor = pause.Reason;
        }

        try
        {
            // Die Wartezeit läuft ab jetzt, bevor jemand über die Pause informiert wird.
            var delay = Task.Delay(retryAfter, _time, wake.Token);
            Report(run, RunStatus.Paused, null, null, pause.Message);
            if (notify)
            {
                Notify(run, RunNotifications.Paused(runId, pause.Reason));
            }

            await delay.ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            _logger.LogInformation("Lauf {RunId} wird vorzeitig fortgesetzt.", runId);
        }
        finally
        {
            lock (_wakeGate)
            {
                _wake = null;
                _pausedFor = null;
            }
        }
    }

    private void Notify(Run run, Notification notification)
    {
        if (run.Kind == RunKind.Overview)
        {
            return;
        }

        try
        {
            _notifier?.Show(notification);
        }
        catch (Exception ex)
        {
            // Eine fehlgeschlagene Benachrichtigung darf den Lauf nicht stören.
            _logger.LogWarning(ex, "Benachrichtigung „{Title}“ nicht gezeigt.", notification.Title);
        }
    }

    private RunStatus Finish(Run run, RunStatus status, string? message)
    {
        _runs.SetStatus(run.Id, status, _time.GetUtcNow());
        _logger.LogInformation("Lauf {RunId} beendet: {Status}.", run.Id, status);
        Report(run, status, null, null, message);
        return status;
    }

    private void Report(Run run, RunStatus runStatus, string? step, RunStepStatus? stepStatus, string? message = null) =>
        _progress.Report(new RunProgress
        {
            RunId = run.Id,
            Kind = run.Kind,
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
