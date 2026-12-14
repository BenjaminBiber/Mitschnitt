using System.Windows;
using System.Windows.Threading;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Mitschnitt.App.Shell;
using Mitschnitt.App.Tray;
using Mitschnitt.App.Web;
using Mitschnitt.Core.Hosting;
using Mitschnitt.Core.Pipeline;
using Mitschnitt.Core.Settings;
using Mitschnitt.Core.Storage.Repositories;
using Mitschnitt.Core.Updates;
using Mitschnitt.Core.Usage;
using Mitschnitt.Host.Abstractions;
using Mitschnitt.Host.Events;

namespace Mitschnitt.App;

/// <summary>WPF-Anwendung: Tray, Hauptfenster, Befehle zweiter Starts, globale Fehlerbehandlung.</summary>
public partial class App : Application
{
    private readonly IServiceProvider _services;
    private readonly SingleInstance _instance;
    private readonly CommandLineOptions _options;
    private readonly ILogger<App> _logger;
    private readonly CancellationTokenSource _listenCancellation = new();
    private TrayIconService? _tray;
    private TrayController? _trayController;
    private MainWindow? _mainWindow;

    public App(IServiceProvider services, SingleInstance instance, CommandLineOptions options)
    {
        _services = services;
        _instance = instance;
        _options = options;
        _logger = services.GetRequiredService<ILogger<App>>();
    }

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        DispatcherUnhandledException += OnDispatcherUnhandledException;
        AppDomain.CurrentDomain.UnhandledException += OnDomainUnhandledException;
        TaskScheduler.UnobservedTaskException += OnUnobservedTaskException;

        _mainWindow = _services.GetRequiredService<MainWindow>();
        _tray = _services.GetRequiredService<TrayIconService>();
        _tray.OpenRequested += (_, _) => ShowMainWindow();
        _tray.ExitRequested += (_, _) => ExitFromTray();
        _tray.PlayLatestRequested += (_, _) => ShowMainWindow();
        _tray.UpdateCheckRequested += (_, _) => CheckForUpdatesFromTray();
        _services.GetRequiredService<UpdateCoordinator>().Changed += (_, state) =>
            Dispatcher.BeginInvoke(() => _services.GetRequiredService<WebViewHost>().PostEvent("update.changed", state));
        _tray.Show();
        _trayController = _services.GetRequiredService<TrayController>();
        _trayController.Start();
        ApplyAutostart();
        _services.GetRequiredService<TrayNotifier>().NavigateRequested += (_, route) => NavigateFromNotification(route);
        _services.GetRequiredService<RunEventForwarder>().Start();
        _services.GetRequiredService<UsageEventForwarder>().Start();
        _services.GetRequiredService<UsageWarningNotifier>().Start();

        _ = Task.Run(() => _instance.ListenAsync(
            command => Dispatcher.BeginInvoke(() => HandleCommand(command)),
            _listenCancellation.Token));

        if (!_options.Background)
        {
            ShowMainWindow();
        }

        if (_options.RunNow)
        {
            HandleCommand(InstanceCommand.RunNow);
        }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _listenCancellation.Cancel();
        _trayController?.Dispose();
        _tray?.Dispose();
        base.OnExit(e);
    }

    private void HandleCommand(InstanceCommand command)
    {
        switch (command)
        {
            case InstanceCommand.Show:
                ShowMainWindow();
                break;
            case InstanceCommand.RunNow:
                _trayController?.StartRun();
                break;
        }
    }

    private void ShowMainWindow()
    {
        _mainWindow?.ShowAndActivate();
    }

    private void NavigateFromNotification(string? route)
    {
        ShowMainWindow();
        if (route is not null)
        {
            _services.GetRequiredService<WebViewHost>().PostEvent("navigate", new { route });
        }
    }

    /// <summary>Tray „Nach Updates suchen“: Bereich „Über &amp; Updates“ öffnen und die Suche starten; das Ergebnis kommt als Ereignis.</summary>
    private void CheckForUpdatesFromTray()
    {
        NavigateFromNotification("#/settings/about");
        _ = _services.GetRequiredService<UpdateCoordinator>().CheckAsync(CancellationToken.None);
    }

    private void ApplyAutostart()
    {
        try
        {
            _services.GetRequiredService<ILoginItem>().Apply(_services.GetRequiredService<SettingsStore>().Load().Autostart);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Autostart-Eintrag konnte nicht angepasst werden.");
        }
    }

    private void ExitFromTray()
    {
        if (_services.GetRequiredService<RunLauncher>().IsActive)
        {
            var answer = MessageBox.Show(
                "Ein Lauf ist aktiv. Lauf wird beim nächsten Start fortgesetzt.\n\nMitschnitt trotzdem beenden?",
                "Mitschnitt beenden",
                MessageBoxButton.OKCancel,
                MessageBoxImage.Question,
                MessageBoxResult.Cancel);
            if (answer != MessageBoxResult.OK)
            {
                return;
            }
        }

        _logger.LogInformation("Beenden über das Tray-Menü.");
        _mainWindow?.CloseForExit();
        Shutdown();
    }

    private void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        _logger.LogError(e.Exception, "Unbehandelter Fehler im UI-Thread.");
        e.Handled = true;
    }

    private void OnDomainUnhandledException(object sender, UnhandledExceptionEventArgs e)
    {
        _logger.LogCritical(e.ExceptionObject as Exception, "Unbehandelter Fehler (beendet: {Terminating}).", e.IsTerminating);
        if (e.IsTerminating)
        {
            Serilog.Log.CloseAndFlush();
        }
    }

    private void OnUnobservedTaskException(object? sender, UnobservedTaskExceptionEventArgs e)
    {
        _logger.LogError(e.Exception, "Unbeobachteter Fehler in einer Task.");
        e.SetObserved();
    }
}
