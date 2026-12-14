using Avalonia;
using Avalonia.Controls;
using Avalonia.Platform;
using Avalonia.Threading;
using Microsoft.Extensions.Logging;
using Mitschnitt.Core.Pipeline;
using Mitschnitt.Core.Settings;
using Mitschnitt.Core.Storage.Repositories;
using Mitschnitt.Core.Tray;
using Mitschnitt.Core.Updates;
using Mitschnitt.Desktop.Services;
using Mitschnitt.Desktop.Shell;
using Mitschnitt.Host.Abstractions;

namespace Mitschnitt.Desktop.Tray;

/// <summary>
/// Symbol im Infobereich bzw. in der Menüleiste mit dem Menü aus <see cref="TrayMenuModel"/>. Hält Tooltip, Symbol und
/// Menüzustand aktuell (bei Fortschritt des Laufs und jede Minute) und führt die Menüpunkte aus.
/// </summary>
public sealed class TrayController : IDisposable
{
    private static readonly TimeSpan _refreshInterval = TimeSpan.FromMinutes(1);

    private readonly DesktopAppLifetime _lifetime;
    private readonly AppStatusService _status;
    private readonly SettingsStore _settings;
    private readonly RunLauncher _launcher;
    private readonly ProgressReporter _progress;
    private readonly UpdateCoordinator _updates;
    private readonly IUiEvents _events;
    private readonly ILogger<TrayController> _logger;
    private readonly Dictionary<string, WindowIcon> _icons = [];
    private readonly NativeMenu _menu = new();
    private TrayIcon? _icon;
    private DispatcherTimer? _timer;
    private TrayPresentation? _shown;
    private bool _quitting;

    public TrayController(
        DesktopAppLifetime lifetime,
        AppStatusService status,
        SettingsStore settings,
        RunLauncher launcher,
        ProgressReporter progress,
        UpdateCoordinator updates,
        IUiEvents events,
        ILogger<TrayController> logger)
    {
        _lifetime = lifetime;
        _status = status;
        _settings = settings;
        _launcher = launcher;
        _progress = progress;
        _updates = updates;
        _events = events;
        _logger = logger;
    }

    /// <summary>Legt das Symbol an; auf dem UI-Thread, nachdem Avalonia läuft.</summary>
    public void Start(Application app)
    {
        _icon = new TrayIcon { ToolTipText = "Mitschnitt", Menu = _menu, IsVisible = true };
        if (OperatingSystem.IsMacOS())
        {
            MacOSProperties.SetIsTemplateIcon(_icon, true);
        }
        else
        {
            // Auf dem Mac öffnet ein Klick immer das Menü; unter Windows öffnet der Linksklick das Fenster.
            _icon.Clicked += (_, _) => _lifetime.ShowWindow();
        }

        TrayIcon.SetIcons(app, [_icon]);
        _progress.Changed += OnProgress;
        _timer = new DispatcherTimer { Interval = _refreshInterval };
        _timer.Tick += (_, _) => Refresh();
        _timer.Start();
        Refresh();
    }

    /// <summary>Stellt Symbol und Menü neu dar; Fehler beim Lesen des Status bleiben im Log.</summary>
    public void Refresh()
    {
        if (_icon is null)
        {
            return;
        }

        try
        {
            var presentation = TrayPresenter.From(_status.Get());
            if (presentation == _shown)
            {
                return;
            }

            _icon.ToolTipText = presentation.ToolTip;
            _icon.Icon = IconFor(presentation.State);
            // Dasselbe Menü neu füllen: Ein neues Menü an einem bestehenden Symbol lehnt Avalonia.Native ab.
            _menu.Items.Clear();
            foreach (var entry in TrayMenuModel.Build(presentation))
            {
                _menu.Items.Add(ToNative(entry));
            }

            _shown = presentation;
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
        _icon?.Dispose();
        _icon = null;
    }

    private NativeMenuItemBase ToNative(TrayMenuEntry entry)
    {
        if (entry.IsSeparator)
        {
            return new NativeMenuItemSeparator();
        }

        var item = new NativeMenuItem(entry.Header) { IsEnabled = entry.IsEnabled };
        if (entry.IsChecked is { } isChecked)
        {
            item.ToggleType = MenuItemToggleType.CheckBox;
            item.IsChecked = isChecked;
        }

        item.Click += (_, _) => Execute(entry);
        return item;
    }

    private void Execute(TrayMenuEntry entry)
    {
        switch (entry.Action)
        {
            case TrayAction.Open:
                _lifetime.ShowWindow();
                break;
            case TrayAction.RunNow:
                StartRun();
                break;
            case TrayAction.PlayLatest:
                PlayLatest();
                break;
            case TrayAction.ToggleEnabled:
                SetEnabled(entry.IsChecked != true);
                break;
            case TrayAction.CheckUpdates:
                CheckForUpdates();
                break;
            case TrayAction.Quit:
                _ = QuitAsync();
                break;
        }
    }

    private void OnProgress(object? sender, RunProgress progress) => Dispatcher.UIThread.Post(Refresh);

    private void PlayLatest()
    {
        try
        {
            if (_status.Get().LatestEpisode is { AudioUrl: not null } episode)
            {
                _lifetime.ShowWindow();
                _events.Post("player.play", new { episode });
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
            _events.Post("status.changed", new { enabled });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Hauptschalter konnte nicht gespeichert werden.");
        }

        _shown = null;
        Refresh();
    }

    /// <summary>Bereich „Über &amp; Updates“ öffnen und die Suche starten; das Ergebnis kommt als Ereignis.</summary>
    private void CheckForUpdates()
    {
        _lifetime.ShowWindow();
        _events.Post("navigate", new { route = "#/settings/about" });
        _ = _updates.CheckAsync(CancellationToken.None);
    }

    private async Task QuitAsync()
    {
        if (_quitting)
        {
            return;
        }

        _quitting = true;
        try
        {
            if (_launcher.IsActive && !await ConfirmDialog.AskAsync(
                    "Mitschnitt beenden", TrayMenuModel.QuitWhileRunningQuestion, "Beenden", _lifetime.Window))
            {
                return;
            }

            _logger.LogInformation("Beenden über das Tray-Menü.");
            _lifetime.Shutdown();
        }
        finally
        {
            _quitting = false;
        }
    }

    private WindowIcon IconFor(TrayIconState state)
    {
        var file = TrayMenuModel.IconFile(state);
        if (!_icons.TryGetValue(file, out var icon))
        {
            using var stream = AssetLoader.Open(new Uri($"avares://Mitschnitt/Assets/{file}"));
            icon = new WindowIcon(stream);
            _icons[file] = icon;
        }

        return icon;
    }
}
