using System.Windows;
using System.Windows.Threading;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using NewsPlug.App.Shell;
using NewsPlug.App.Tray;
using NewsPlug.App.Web;
using NewsPlug.Core.Hosting;
using NewsPlug.Core.Pipeline;
using NewsPlug.Core.Storage.Repositories;

namespace NewsPlug.App;

/// <summary>WPF-Anwendung: Tray, Hauptfenster, Befehle zweiter Starts, globale Fehlerbehandlung.</summary>
public partial class App : Application
{
    private readonly IServiceProvider _services;
    private readonly SingleInstance _instance;
    private readonly CommandLineOptions _options;
    private readonly ILogger<App> _logger;
    private readonly CancellationTokenSource _listenCancellation = new();
    private TrayIconService? _tray;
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
        _tray.Show();
        _services.GetRequiredService<TrayNotifier>().NavigateRequested += (_, route) => NavigateFromNotification(route);
        _services.GetRequiredService<RunEventForwarder>().Start();
        _services.GetRequiredService<UsageEventForwarder>().Start();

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
                if (!_services.GetRequiredService<RunLauncher>().TryStart(RunTrigger.Manual))
                {
                    _logger.LogInformation("Lauf auf Wunsch nicht gestartet, es ist bereits einer aktiv.");
                }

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

    private void ExitFromTray()
    {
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
