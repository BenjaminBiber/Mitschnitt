using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Mitschnitt.Core.Channels;
using Mitschnitt.Core.Scheduling;
using Mitschnitt.Core.Settings;
using Mitschnitt.Core.Storage.Repositories;

namespace Mitschnitt.Core.Pipeline;

/// <summary>
/// Startet Läufe auf Wunsch (Knopf „Folge jetzt erzeugen“, <c>--run-now</c>) im Hintergrund und lehnt ab, solange ein Lauf
/// aktiv ist (quickstart.md › V6). Das Sammelfenster reicht vom Ende des letzten abgeschlossenen Laufs, höchstens aber
/// das längste Aktualitätsfenster der aktiven Kanäle zurück (data-model.md › runs.collect_since). Beim Beenden der App wird der Lauf
/// abgebrochen und bleibt zum Fortsetzen aktiv.
/// </summary>
public sealed class RunLauncher : IDisposable
{
    private readonly RunOrchestrator _orchestrator;
    private readonly RunRepository _runs;
    private readonly SettingsStore _settings;
    private readonly TimeProvider _time;
    private readonly ILogger<RunLauncher> _logger;
    private readonly ChannelRepository? _channels;
    private readonly CancellationTokenSource _stopping = new();
    private readonly Lock _gate = new();
    private Task _current = Task.CompletedTask;

    /// <summary>Erstellt den Starter.</summary>
    public RunLauncher(
        RunOrchestrator orchestrator,
        RunRepository runs,
        SettingsStore settings,
        TimeProvider? time = null,
        ILogger<RunLauncher>? logger = null,
        ChannelRepository? channels = null)
    {
        _channels = channels;
        _orchestrator = orchestrator ?? throw new ArgumentNullException(nameof(orchestrator));
        _runs = runs ?? throw new ArgumentNullException(nameof(runs));
        _settings = settings ?? throw new ArgumentNullException(nameof(settings));
        _time = time ?? TimeProvider.System;
        _logger = logger ?? NullLogger<RunLauncher>.Instance;
    }

    /// <summary>Ein Lauf ist gestartet, wird ausgeführt oder wartet in der Datenbank auf Fortsetzung.</summary>
    public bool IsActive
    {
        get
        {
            lock (_gate)
            {
                return IsBusy();
            }
        }
    }

    /// <summary>Der zuletzt gestartete Lauf im Hintergrund; für Tests und geordnetes Beenden.</summary>
    public Task Completion
    {
        get
        {
            lock (_gate)
            {
                return _current;
            }
        }
    }

    /// <summary>Startet einen Lauf im Hintergrund.</summary>
    /// <returns>false, wenn schon ein Lauf aktiv ist oder die App beendet wird.</returns>
    public bool TryStart(RunTrigger trigger, RunKind kind = RunKind.Podcast)
    {
        lock (_gate)
        {
            if (_stopping.IsCancellationRequested || IsBusy())
            {
                return false;
            }

            var request = new RunRequest { Kind = kind, Trigger = trigger, CollectSince = CollectSince(kind) };
            _current = Task.Run(() => RunAsync(token => _orchestrator.StartAsync(request, token)));
            return true;
        }
    }

    /// <summary>
    /// „Lauf erneut anstoßen“: ein pausierter Lauf versucht es sofort wieder, ein offener Lauf ohne Ausführung wird am
    /// Checkpoint fortgesetzt; ist kein Lauf aktiv (letzter abgebrochen oder blockiert), startet ein neuer manueller Lauf.
    /// </summary>
    public RunRetryResult TryRetry()
    {
        lock (_gate)
        {
            if (_stopping.IsCancellationRequested)
            {
                return RunRetryResult.Busy;
            }

            if (_orchestrator.RetryNow())
            {
                return RunRetryResult.Resumed;
            }

            if (!_current.IsCompleted || _orchestrator.IsBusy)
            {
                return RunRetryResult.Busy;
            }

            if (_runs.GetActive() is not null)
            {
                _current = Task.Run(() => RunAsync(token => _orchestrator.ResumeAsync(token)));
                return RunRetryResult.Resumed;
            }

            var request = new RunRequest { Trigger = RunTrigger.Manual, CollectSince = CollectSince() };
            _current = Task.Run(() => RunAsync(token => _orchestrator.StartAsync(request, token)));
            return RunRetryResult.Started;
        }
    }

    /// <summary>
    /// Beginn des Sammelfensters für einen Lauf ab jetzt. Der Podcast-Lauf zählt ab dem letzten Podcast-Lauf, weil nur er
    /// über die Websuche sammelt; der Überblicks-Lauf ab dem letzten Lauf jeder Art.
    /// </summary>
    public DateTimeOffset CollectSince(RunKind kind = RunKind.Podcast) => ScheduleCalculator.CollectSince(
        _runs.GetLatestCompleted(kind == RunKind.Podcast ? kind : null)?.FinishedAt, _time.GetUtcNow(), FreshnessDays());

    /// <summary>Bricht einen laufenden Lauf ab; er bleibt aktiv und wird beim nächsten Start fortgesetzt.</summary>
    public void Dispose() => _stopping.Cancel();

    private bool IsBusy() => !_current.IsCompleted || _orchestrator.IsBusy || _runs.GetActive() is not null;

    private int FreshnessDays()
    {
        try
        {
            return Math.Max(1, ChannelScope.MaxFreshnessDays(_channels?.List() ?? [], _settings.Load()));
        }
        catch (InvalidDataException ex)
        {
            _logger.LogWarning(ex, "Einstellungen unlesbar, Sammelfenster mit Standardwert.");
            return new AppSettings().FreshnessDays;
        }
    }

    private async Task RunAsync(Func<CancellationToken, Task<RunStartResult>> run)
    {
        try
        {
            var result = await run(_stopping.Token).ConfigureAwait(false);
            if (result.Status == RunStartStatus.Busy)
            {
                _logger.LogInformation("Lauf nicht gestartet, Lauf {RunId} ist schon aktiv.", result.RunId);
            }
        }
        catch (OperationCanceledException) when (_stopping.IsCancellationRequested)
        {
            _logger.LogInformation("Lauf beim Beenden der App unterbrochen; er wird beim nächsten Start fortgesetzt.");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Lauf ist unerwartet abgebrochen.");
        }
    }
}
