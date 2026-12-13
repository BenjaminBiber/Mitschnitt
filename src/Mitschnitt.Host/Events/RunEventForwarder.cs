using Microsoft.Extensions.Logging;
using Mitschnitt.Host.Abstractions;
using Mitschnitt.Core.Pipeline;
using Mitschnitt.Core.Storage.Repositories;

namespace Mitschnitt.Host.Events;

/// <summary>
/// Leitet den Fortschritt des Laufs als Bridge-Ereignisse <c>run.progress</c> und <c>run.finished</c> an die Oberfläche
/// weiter (contracts/webview-bridge.md › Ereignisse). Der Lauf meldet auf seinem Thread; zugestellt wird auf dem UI-Thread der Hülle (<see cref="IUiEvents"/>).
/// </summary>
public sealed class RunEventForwarder : IDisposable
{
    private readonly ProgressReporter _progress;
    private readonly EpisodeRepository _episodes;
    private readonly IUiEvents _events;
    private readonly ILogger<RunEventForwarder> _logger;
    private bool _started;

    public RunEventForwarder(ProgressReporter progress, EpisodeRepository episodes, IUiEvents events, ILogger<RunEventForwarder> logger)
    {
        _progress = progress;
        _episodes = episodes;
        _events = events;
        _logger = logger;
    }

    /// <summary>Beginnt mit dem Weiterleiten; mehrfacher Aufruf schadet nicht.</summary>
    public void Start()
    {
        if (_started)
        {
            return;
        }

        _started = true;
        _progress.Changed += OnChanged;
    }

    public void Dispose()
    {
        _progress.Changed -= OnChanged;
    }

    private void OnChanged(object? sender, RunProgress progress)
    {
        try
        {
            var (type, payload) = progress.IsFinished
                ? ("run.finished", (object)RunFinishedPayload.From(progress, _episodes.GetByRun(progress.RunId)?.Id))
                : ("run.progress", RunProgressPayload.From(progress));
            _events.Post(type, payload);
        }
        catch (Exception ex)
        {
            // Ein Fehler beim Melden darf den Lauf nicht stören.
            _logger.LogWarning(ex, "Fortschritt von Lauf {RunId} konnte nicht gemeldet werden.", progress.RunId);
        }
    }
}
