using System.Threading.Channels;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using NewsPlug.Core.Claude;
using NewsPlug.Core.Projects;
using NewsPlug.Core.Storage.Repositories;

namespace NewsPlug.App.Hosting;

/// <summary>
/// Aktualisiert Projekt-Steckbriefe im Hintergrund: beim Eintragen und auf Wunsch über <see cref="Request"/>,
/// sonst stündlich für fällige Projekte (wöchentlich, <see cref="BriefService.IsDue"/>). Jede Aktualisierung hält
/// das <see cref="ClaudeCallGate"/> und läuft daher nie parallel zu den Claude-Aufrufen eines Laufs.
/// </summary>
public sealed class BriefRefreshHostedService : BackgroundService
{
    private static readonly TimeSpan _checkInterval = TimeSpan.FromHours(1);

    private readonly BriefService _briefs;
    private readonly ProjectRepository _projects;
    private readonly ClaudeCallGate _gate;
    private readonly TimeProvider _time;
    private readonly ILogger<BriefRefreshHostedService> _logger;
    private readonly Channel<(long ProjectId, bool Force)> _requests =
        Channel.CreateUnbounded<(long, bool)>(new UnboundedChannelOptions { SingleReader = true });

    public BriefRefreshHostedService(
        BriefService briefs, ProjectRepository projects, ClaudeCallGate gate, TimeProvider time, ILogger<BriefRefreshHostedService> logger)
    {
        _briefs = briefs;
        _projects = projects;
        _gate = gate;
        _time = time;
        _logger = logger;
    }

    /// <summary>Fordert die Aktualisierung eines Projekts an (beim Eintragen oder auf Wunsch des Nutzers).</summary>
    public void Request(long projectId, bool force = false) => _requests.Writer.TryWrite((projectId, force));

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(_checkInterval, _time);
        var tick = timer.WaitForNextTickAsync(stoppingToken).AsTask();
        await RefreshDueAsync(stoppingToken).ConfigureAwait(false);

        while (!stoppingToken.IsCancellationRequested)
        {
            var request = _requests.Reader.WaitToReadAsync(stoppingToken).AsTask();
            try
            {
                var finished = await Task.WhenAny(request, tick).ConfigureAwait(false);
                if (finished == tick)
                {
                    await tick.ConfigureAwait(false);
                    tick = timer.WaitForNextTickAsync(stoppingToken).AsTask();
                    await RefreshDueAsync(stoppingToken).ConfigureAwait(false);
                }

                while (_requests.Reader.TryRead(out var next))
                {
                    await RefreshAsync(next.ProjectId, next.Force, stoppingToken).ConfigureAwait(false);
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
        }
    }

    private async Task RefreshDueAsync(CancellationToken cancellationToken)
    {
        var now = _time.GetUtcNow();
        foreach (var project in _projects.ListEnabled().Where(p => BriefService.IsDue(p, now)))
        {
            await RefreshAsync(project.Id, force: false, cancellationToken).ConfigureAwait(false);
        }
    }

    private async Task RefreshAsync(long projectId, bool force, CancellationToken cancellationToken)
    {
        using var _ = await _gate.EnterAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var result = await _briefs.RefreshAsync(projectId, force, cancellationToken).ConfigureAwait(false);
            _logger.LogInformation("Steckbrief {ProjectId}: {Status} ({Outcome}).", projectId, result.Status, result.Outcome);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogError(ex, "Steckbrief {ProjectId} konnte nicht aktualisiert werden.", projectId);
        }
    }
}
