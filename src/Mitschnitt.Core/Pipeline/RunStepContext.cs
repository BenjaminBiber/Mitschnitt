using Mitschnitt.Core.Storage.Repositories;

namespace Mitschnitt.Core.Pipeline;

/// <summary>Was ein <see cref="IRunStep"/> über seinen Lauf weiß und tun darf; threadsicher für parallele Elemente.</summary>
public sealed class RunStepContext
{
    private readonly RunCheckpointStore _checkpoints;
    private readonly RunNotes _notes;
    private readonly RunRepository _runs;
    private readonly ProgressReporter _progress;

    internal RunStepContext(Run run, string step, RunCheckpointStore checkpoints, RunNotes notes, RunRepository runs, ProgressReporter progress)
    {
        Run = run;
        Step = step;
        _checkpoints = checkpoints;
        _notes = notes;
        _runs = runs;
        _progress = progress;
    }

    /// <summary>Der Lauf.</summary>
    public Run Run { get; }

    /// <summary>ID des Laufs.</summary>
    public long RunId => Run.Id;

    /// <summary>Name des ausgeführten Schritts.</summary>
    public string Step { get; }

    /// <summary>Bisherige Hinweise des Laufs.</summary>
    public IReadOnlyList<string> Notes => _notes.Items;

    /// <summary>Hält einen Hinweis in <c>runs.notes</c> fest (ausgefallene Quelle, Ersatzstimme, …); der Lauf endet dann mit <c>PARTIAL</c>.</summary>
    public void AddNote(string note) => _notes.Add(note);

    /// <summary>Ergebnis eines erledigten Checkpoints dieses Laufs, sonst null.</summary>
    public string? GetOutput(string step, string itemKey = "")
    {
        var checkpoint = _checkpoints.Get(RunId, step, itemKey);
        return checkpoint?.Status == RunStepStatus.Done ? checkpoint.Output : null;
    }

    /// <summary>Checkpoint dieses Laufs in jedem Zustand oder null.</summary>
    public RunStep? GetCheckpoint(string step, string itemKey = "") => _checkpoints.Get(RunId, step, itemKey);

    /// <summary>Hält Version und Profil des <c>claude</c>-Programms am Lauf fest.</summary>
    public void SetClaudeInfo(string? cliVersion, string? profile) => _runs.SetClaudeInfo(RunId, cliVersion, profile);

    /// <summary>Meldet den Teilfortschritt, z. B. Thema 3 von 6.</summary>
    public void ReportItem(int position, int count) => _progress.Report(new RunProgress
    {
        RunId = RunId,
        Kind = Run.Kind,
        RunStatus = RunStatus.Running,
        Step = Step,
        Item = $"{position}/{count}",
        StepStatus = RunStepStatus.Running,
    });

    /// <summary>
    /// Führt ein Element des Schritts mit eigenem Checkpoint (<c>item_key</c>) aus. Ist es schon <c>DONE</c> oder
    /// <c>SKIPPED</c>, wird <paramref name="work"/> nicht aufgerufen und das gespeicherte Ergebnis geliefert.
    /// Andere Ausnahmen als Pause, Blockade und Abbruch werden zu <see cref="StepResultKind.Failed"/>.
    /// </summary>
    /// <param name="itemKey">Schlüssel des Elements.</param>
    /// <param name="work">Die Arbeit.</param>
    /// <param name="cancellationToken">Abbruch.</param>
    /// <param name="reuse">
    /// Prüft die gespeicherte Ausgabe eines <c>DONE</c>-Checkpoints; liefert sie false, wird das Element neu ausgeführt
    /// (z. B. Abschnitt der Vertonung mit geändertem Text). Null: immer wiederverwenden.
    /// </param>
    public async Task<StepResult> RunItemAsync(
        string itemKey,
        Func<CancellationToken, Task<StepResult>> work,
        CancellationToken cancellationToken,
        Func<string?, bool>? reuse = null)
    {
        ArgumentException.ThrowIfNullOrEmpty(itemKey);
        ArgumentNullException.ThrowIfNull(work);

        var existing = _checkpoints.Get(RunId, Step, itemKey);
        if (RunCheckpointStore.IsCompleted(existing)
            && (existing!.Status != RunStepStatus.Done || reuse is null || reuse(existing.Output)))
        {
            return existing.Status == RunStepStatus.Done ? StepResult.Done(existing.Output) : StepResult.Skipped(existing.Error);
        }

        var checkpointId = _checkpoints.Start(RunId, Step, itemKey);
        StepResult result;
        try
        {
            result = await work(cancellationToken).ConfigureAwait(false);
        }
        catch (RunPauseException)
        {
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
            // Ob ein fehlgeschlagenes Element den Schritt scheitern lässt, entscheidet der Schritt.
            result = StepResult.Failed(ex.Message);
        }

        _checkpoints.Finish(checkpointId, result);
        return result;
    }
}
