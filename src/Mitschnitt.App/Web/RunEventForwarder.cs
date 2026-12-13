using System.Windows;
using Microsoft.Extensions.Logging;
using Mitschnitt.Core.Pipeline;
using Mitschnitt.Core.Storage.Repositories;

namespace Mitschnitt.App.Web;

/// <summary>
/// Leitet den Fortschritt des Laufs als Bridge-Ereignisse <c>run.progress</c> und <c>run.finished</c> an die Oberfläche
/// weiter (contracts/webview-bridge.md › Ereignisse). Der Lauf meldet auf seinem Thread; gesendet wird auf dem UI-Thread.
/// </summary>
public sealed class RunEventForwarder : IDisposable
{
    private readonly ProgressReporter _progress;
    private readonly EpisodeRepository _episodes;
    private readonly WebViewHost _webView;
    private readonly ILogger<RunEventForwarder> _logger;
    private bool _started;

    public RunEventForwarder(ProgressReporter progress, EpisodeRepository episodes, WebViewHost webView, ILogger<RunEventForwarder> logger)
    {
        _progress = progress;
        _episodes = episodes;
        _webView = webView;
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
            Application.Current?.Dispatcher.BeginInvoke(() => _webView.PostEvent(type, payload));
        }
        catch (Exception ex)
        {
            // Ein Fehler beim Melden darf den Lauf nicht stören.
            _logger.LogWarning(ex, "Fortschritt von Lauf {RunId} konnte nicht gemeldet werden.", progress.RunId);
        }
    }
}
