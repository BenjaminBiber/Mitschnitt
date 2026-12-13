using System.Windows;
using System.Windows.Threading;
using Microsoft.Extensions.Logging;
using Mitschnitt.App.Web;
using Mitschnitt.Core.Pipeline;
using Mitschnitt.Core.Settings;
using Mitschnitt.Core.Storage.Repositories;
using Mitschnitt.Core.Tray;

namespace Mitschnitt.App.Tray;

/// <summary>
/// Hält Tooltip, Icon-Zustand und Menü des Trays aktuell (bei Fortschritt des Laufs und jede Minute) und setzt
/// „Folge jetzt erzeugen“, „Letzte Folge abspielen“ und den Hauptschalter um.
/// </summary>
public sealed class TrayController : IDisposable
{
    private static readonly TimeSpan _refreshInterval = TimeSpan.FromMinutes(1);

    private readonly TrayIconService _tray;
    private readonly AppStatusService _status;
    private readonly SettingsStore _settings;
    private readonly RunLauncher _launcher;
    private readonly ProgressReporter _progress;
    private readonly WebViewHost _webView;
    private readonly ILogger<TrayController> _logger;
    private DispatcherTimer? _timer;

    public TrayController(
        TrayIconService tray,
        AppStatusService status,
        SettingsStore settings,
        RunLauncher launcher,
        ProgressReporter progress,
        WebViewHost webView,
        ILogger<TrayController> logger)
    {
        _tray = tray;
        _status = status;
        _settings = settings;
        _launcher = launcher;
        _progress = progress;
        _webView = webView;
        _logger = logger;
    }

    /// <summary>Verbindet Menü und Aktualisierung; auf dem UI-Thread aufrufen, nachdem das Icon angelegt ist.</summary>
    public void Start()
    {
        _tray.RunNowRequested += (_, _) => StartRun();
        _tray.PlayLatestRequested += (_, _) => PlayLatest();
        _tray.EnabledToggled += (_, enabled) => SetEnabled(enabled);
        _progress.Changed += OnProgress;
        _timer = new DispatcherTimer { Interval = _refreshInterval };
        _timer.Tick += (_, _) => Refresh();
        _timer.Start();
        Refresh();
    }

    /// <summary>Stellt den Tray neu dar; Fehler beim Lesen des Status bleiben im Log.</summary>
    public void Refresh()
    {
        try
        {
            _tray.Apply(TrayPresenter.From(_status.Get()));
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Tray-Status konnte nicht ermittelt werden.");
        }
    }

    /// <summary>Startet einen Lauf von Hand; ist schon einer aktiv, passiert nichts.</summary>
    public bool StartRun()
    {
        var started = _launcher.TryStart(RunTrigger.Manual);
        if (!started)
        {
            _logger.LogInformation("Lauf auf Wunsch nicht gestartet, es ist bereits einer aktiv.");
        }

        Refresh();
        return started;
    }

    public void Dispose()
    {
        _progress.Changed -= OnProgress;
        _timer?.Stop();
    }

    private void OnProgress(object? sender, RunProgress progress) =>
        Application.Current?.Dispatcher.BeginInvoke(Refresh);

    private void PlayLatest()
    {
        try
        {
            if (_status.Get().LatestEpisode is { AudioUrl: not null } episode)
            {
                _webView.PostEvent("player.play", new { episode });
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Letzte Folge konnte nicht abgespielt werden.");
        }
    }

    private void SetEnabled(bool enabled)
    {
        try
        {
            _settings.Save(_settings.Load() with { Enabled = enabled });
            _logger.LogInformation("Hauptschalter über das Tray-Menü: {Enabled}.", enabled);
            _webView.PostEvent("status.changed", new { enabled });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Hauptschalter konnte nicht gespeichert werden.");
        }

        Refresh();
    }
}
