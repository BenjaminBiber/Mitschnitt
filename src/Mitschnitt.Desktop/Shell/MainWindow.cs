using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform;
using Microsoft.Extensions.Logging;
using Mitschnitt.Desktop.Services;
using Mitschnitt.Host.Content;

namespace Mitschnitt.Desktop.Shell;

/// <summary>
/// Hauptfenster mit einem NativeWebView. Beim ersten Zeigen startet die Inhaltsquelle und die Oberfläche lädt.
/// Schließen versteckt nur; beendet wird über das Symbol-Menü.
/// </summary>
public sealed class MainWindow : Window
{
    private readonly WebViewBridge _bridge;
    private readonly IContentSource _content;
    private readonly ILogger<MainWindow> _logger;
    private readonly Grid _root = new();
    private bool _loading;
    private bool _allowClose;

    private readonly DesktopAppLifetime _lifetime;

    public MainWindow(WebViewBridge bridge, IContentSource content, DesktopAppLifetime lifetime, ILogger<MainWindow> logger)
    {
        _lifetime = lifetime;
        _bridge = bridge;
        _content = content;
        _logger = logger;
        Title = "Mitschnitt";
        Width = 1100;
        Height = 750;
        MinWidth = 900;
        MinHeight = 600;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Background = Brushes.White;
        Icon = new WindowIcon(AssetLoader.Open(new Uri("avares://Mitschnitt/Assets/app.ico")));
        Content = _root;
        Opened += OnOpened;
    }

    /// <summary>Schließt das Fenster wirklich (beim Beenden der App).</summary>
    public void CloseForExit()
    {
        _allowClose = true;
        Close();
    }

    protected override void OnClosing(WindowClosingEventArgs e)
    {
        if (!_allowClose && !e.IsProgrammatic)
        {
            e.Cancel = true;
            _lifetime.HideWindow();
        }

        base.OnClosing(e);
    }

    private async void OnOpened(object? sender, EventArgs e)
    {
        if (_loading)
        {
            return;
        }

        _loading = true;
        try
        {
            await _content.StartAsync(CancellationToken.None);
            var webView = new NativeWebView();
            _root.Children.Add(webView);
            _bridge.Attach(webView);
            _logger.LogInformation("Oberfläche lädt von {Origin}.", _content.Origin);
            webView.Navigate(_content.StartUrl);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Die Oberfläche konnte nicht gestartet werden.");
            _root.Children.Clear();
            _root.Children.Add(new TextBlock
            {
                Text = "Die Oberfläche konnte nicht geladen werden. Details stehen im Log im Datenordner unter „logs“.",
                TextWrapping = TextWrapping.Wrap,
                FontSize = 15,
                Margin = new Avalonia.Thickness(32),
                Foreground = Brushes.Black,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
            });
        }
    }
}
