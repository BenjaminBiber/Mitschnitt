using System.Net.NetworkInformation;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Mitschnitt.Core.Pipeline;

namespace Mitschnitt.Host.Hosting;

/// <summary>
/// Führt Läufe außerhalb des UI-Threads aus. Beim Start wird ein offener Lauf (<c>RUNNING</c>/<c>PAUSED</c>) am letzten
/// Checkpoint fortgesetzt; erst danach meldet <see cref="Ready"/>, damit der Zeitplan nicht parallel nachholt.
/// </summary>
public sealed class PipelineHostedService : BackgroundService
{
    private readonly RunOrchestrator _orchestrator;
    private readonly ILogger<PipelineHostedService> _logger;
    private readonly TaskCompletionSource _ready = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private CancellationToken _stopping;

    public PipelineHostedService(RunOrchestrator orchestrator, ILogger<PipelineHostedService> logger)
    {
        _orchestrator = orchestrator;
        _logger = logger;
    }

    /// <summary>Abgeschlossen, sobald der offene Lauf vom letzten App-Ende geprüft und gegebenenfalls gestartet ist.</summary>
    public Task Ready => _ready.Task;

    /// <summary>In diesem Prozess läuft gerade ein Lauf.</summary>
    public bool IsBusy => _orchestrator.IsBusy;

    /// <summary>Startet einen Lauf im Hintergrund; false, wenn schon einer läuft.</summary>
    public bool TryStart(RunRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (_orchestrator.IsBusy)
        {
            return false;
        }

        _ = Task.Run(() => RunAsync(() => _orchestrator.StartAsync(request, _stopping)));
        return true;
    }

    public override void Dispose()
    {
        NetworkChange.NetworkAvailabilityChanged -= OnNetworkAvailabilityChanged;
        base.Dispose();
    }

    protected override Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _stopping = stoppingToken;
        // Ein ohne Netz pausierter Lauf wartet nicht die vollen 10 Minuten, sobald die Verbindung zurück ist (quickstart V14).
        NetworkChange.NetworkAvailabilityChanged += OnNetworkAvailabilityChanged;
        return Task.Run(async () =>
        {
            // Erst nach dem fortgesetzten Lauf plant der Zeitplan; so entsteht kein zweiter Lauf daneben.
            await RunAsync(() => _orchestrator.ResumeAsync(stoppingToken)).ConfigureAwait(false);
            _ready.TrySetResult();
        }, CancellationToken.None);
    }

    private void OnNetworkAvailabilityChanged(object? sender, NetworkAvailabilityEventArgs e)
    {
        if (e.IsAvailable && _orchestrator.RetryNow(RunPauseReason.NoNetwork))
        {
            _logger.LogInformation("Netz wieder verfügbar – pausierter Lauf wird fortgesetzt.");
        }
    }

    private async Task RunAsync(Func<Task<RunStartResult>> run)
    {
        try
        {
            var result = await run().ConfigureAwait(false);
            if (result.Status == RunStartStatus.Completed)
            {
                _logger.LogInformation("Lauf {RunId} abgeschlossen: {Status}.", result.RunId, result.FinalStatus);
            }
        }
        catch (OperationCanceledException) when (_stopping.IsCancellationRequested)
        {
            _logger.LogInformation("Lauf beim Beenden unterbrochen; er wird beim nächsten Start fortgesetzt.");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Lauf ist abgestürzt.");
        }
    }
}
