using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Themes.Fluent;
using Avalonia.Threading;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Mitschnitt.Core.Hosting;
using Mitschnitt.Core.Settings;
using Mitschnitt.Core.Updates;
using Mitschnitt.Core.Usage;
using Mitschnitt.Desktop.Services;
using Mitschnitt.Desktop.Shell;
using Mitschnitt.Desktop.Tray;
using Mitschnitt.Host.Abstractions;
using Mitschnitt.Host.Events;

namespace Mitschnitt.Desktop;

/// <summary>
/// Avalonia-Anwendung nach dem Muster von MCACC: Symbol im Infobereich bzw. in der Menüleiste, ein Fenster, das kommt
/// und geht, Befehle zweiter Starts und globale Fehlerbehandlung (plan-mac-windows.md › 4.2).
/// </summary>
public sealed class App : Application
{
    private readonly IServiceProvider _services;
    private readonly SingleInstance _instance;
    private readonly CommandLineOptions _options;
    private readonly ILogger<App> _logger;
    private readonly CancellationTokenSource _listenCancellation = new();
    private TrayController? _tray;

    public App(IServiceProvider services, SingleInstance instance, CommandLineOptions options)
    {
        _services = services;
        _instance = instance;
        _options = options;
        _logger = services.GetRequiredService<ILogger<App>>();
        Name = "Mitschnitt";
    }

    public override void Initialize() => Styles.Add(new FluentTheme());

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            Start(desktop);
        }

        base.OnFrameworkInitializationCompleted();
    }

    private void Start(IClassicDesktopStyleApplicationLifetime desktop)
    {
        desktop.ShutdownMode = ShutdownMode.OnExplicitShutdown;
        Dispatcher.UIThread.UnhandledException += (_, e) =>
        {
            _logger.LogError(e.Exception, "Unbehandelter Fehler im UI-Thread.");
            e.Handled = true;
        };

        var lifetime = _services.GetRequiredService<DesktopAppLifetime>();
        var window = _services.GetRequiredService<MainWindow>();
        lifetime.Window = window;

        var events = _services.GetRequiredService<IUiEvents>();
        _services.GetRequiredService<UpdateCoordinator>().Changed += (_, state) => events.Post("update.changed", state);
        _tray = _services.GetRequiredService<TrayController>();
        _tray.Start(this);
        ApplyAutostart();
        _services.GetRequiredService<RunEventForwarder>().Start();
        _services.GetRequiredService<UsageEventForwarder>().Start();
        _services.GetRequiredService<UsageWarningNotifier>().Start();

        // Klick auf einen Windows-Toast: Fenster zeigen und zur Route der Benachrichtigung springen.
        if (_services.GetService<INotificationNavigation>() is { } notifications)
        {
            notifications.NavigateRequested += (_, route) => Dispatcher.UIThread.Post(() =>
            {
                lifetime.ShowWindow();
                if (route is not null)
                {
                    events.Post("navigate", new { route });
                }
            });
        }

        // Klick auf das Dock-Symbol, auch nachdem das Fenster versteckt wurde.
        if (TryGetFeature(typeof(IActivatableLifetime)) is IActivatableLifetime activatable)
        {
            activatable.Activated += (_, e) =>
            {
                if (e.Kind == ActivationKind.Reopen)
                {
                    lifetime.ShowWindow();
                }
            };
        }

        _ = Task.Run(() => _instance.ListenAsync(
            command => Dispatcher.UIThread.Post(() => HandleCommand(command)),
            _listenCancellation.Token));

        desktop.Exit += (_, _) =>
        {
            _listenCancellation.Cancel();
            _tray?.Dispose();
        };

        lifetime.Attach(desktop);
        if (!_options.Background)
        {
            lifetime.ShowWindow();
        }

        if (_options.RunNow)
        {
            HandleCommand(InstanceCommand.RunNow);
        }
    }

    private void HandleCommand(InstanceCommand command)
    {
        switch (command)
        {
            case InstanceCommand.Show:
                _services.GetRequiredService<DesktopAppLifetime>().ShowWindow();
                break;
            case InstanceCommand.RunNow:
                _tray?.StartRun();
                break;
        }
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
}
