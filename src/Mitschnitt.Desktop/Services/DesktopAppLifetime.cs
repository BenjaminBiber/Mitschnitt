using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Threading;
using Mitschnitt.Host.Abstractions;

namespace Mitschnitt.Desktop.Services;

/// <summary>
/// Zeigt, versteckt und beendet: das Fenster kommt und geht, nur „Beenden“ oder das Ende des Dienst-Hosts beenden den
/// Prozess (plan-mac-windows.md › 4.2, Befund 12.3 Nr. 2).
/// </summary>
public sealed class DesktopAppLifetime(IDockIcon dock)
{
    private IClassicDesktopStyleApplicationLifetime? _desktop;
    private bool _shutdownRequested;

    /// <summary>Nachdem das Fenster gezeigt wurde.</summary>
    public event Action? Shown;

    /// <summary>Das Hauptfenster; gesetzt, sobald Avalonia läuft.</summary>
    public Window? Window { get; set; }

    /// <summary>Wurde das Fenster schon einmal gezeigt.</summary>
    public bool WasShown { get; private set; }

    /// <summary>Verbindet mit Avalonia; ein schon verlangtes Beenden wird jetzt ausgeführt.</summary>
    public void Attach(IClassicDesktopStyleApplicationLifetime desktop)
    {
        _desktop = desktop;
        if (_shutdownRequested)
        {
            Shutdown();
        }
    }

    /// <summary>Zeigt das Fenster und holt es nach vorn; von jedem Thread aus.</summary>
    public void ShowWindow() => OnUiThread(() =>
    {
        if (Window is not { } window)
        {
            return;
        }

        dock.SetVisible(true);
        window.Show();
        if (window.WindowState == WindowState.Minimized)
        {
            window.WindowState = WindowState.Normal;
        }

        window.Activate();
        WasShown = true;
        Shown?.Invoke();
    });

    /// <summary>
    /// Versteckt das Fenster; das WebView bleibt bestehen, eine Folge spielt weiter. Auf dem Mac verschwindet auch das
    /// Dock-Symbol, nur die Menüleiste bleibt.
    /// </summary>
    public void HideWindow() => Dispatcher.UIThread.Post(() =>
    {
        if (Window is not { IsVisible: true } window)
        {
            return;
        }

        window.Hide();
        dock.SetVisible(false);
    });

    /// <summary>Beendet die Fensterschleife; danach stoppt <c>Program</c> den Dienst-Host. Von jedem Thread aus.</summary>
    public void Shutdown()
    {
        _shutdownRequested = true;
        if (_desktop is { } desktop)
        {
            Dispatcher.UIThread.Post(() => desktop.Shutdown());
        }
    }

    private static void OnUiThread(Action action)
    {
        if (Dispatcher.UIThread.CheckAccess())
        {
            action();
        }
        else
        {
            Dispatcher.UIThread.Post(action);
        }
    }
}
