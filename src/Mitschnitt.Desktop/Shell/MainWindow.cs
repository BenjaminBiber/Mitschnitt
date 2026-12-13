using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform;
using Microsoft.Extensions.Logging;
using Mitschnitt.Core.Hosting;
using Mitschnitt.Desktop.Content;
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

    private static readonly TimeSpan _adapterTimeout = TimeSpan.FromSeconds(30);
    private readonly DesktopAppLifetime _lifetime;
    private readonly AppPaths _paths;

    public MainWindow(WebViewBridge bridge, IContentSource content, DesktopAppLifetime lifetime, AppPaths paths, ILogger<MainWindow> logger)
    {
        _lifetime = lifetime;
        _paths = paths;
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

    private void OnEnvironmentRequested(object? sender, WebViewEnvironmentRequestedEventArgs e)
    {
        e.EnableDevTools = IsDebugBuild;
        if (e is WindowsWebView2EnvironmentRequestedEventArgs webView2)
        {
            // Derselbe Ordner wie bei der WPF-App (%AppData%\Mitschnitt\webview).
            webView2.UserDataFolder = _paths.WebView;
        }
    }

    private void ApplyPlatformDefaults(NativeWebView webView)
    {
#if MITSCHNITT_WINDOWS
        if (!WebView2Defaults.TryApply(webView, IsDebugBuild))
        {
            _logger.LogWarning("Kein WebView2 hinter dem WebView; Einstellungen bleiben auf Standard.");
        }
#endif
    }

#if DEBUG
    private const bool IsDebugBuild = true;
#else
    private const bool IsDebugBuild = false;
#endif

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
            webView.EnvironmentRequested += OnEnvironmentRequested;
            var adapter = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            webView.AdapterCreated += (_, _) => adapter.TrySetResult();
            _root.Children.Add(webView);
            _bridge.Attach(webView);

            // Unter Windows erst das WebView2 einrichten (Einstellungen, ggf. Ordnerzuordnung), dann laden.
            if (OperatingSystem.IsWindows() || _content is IWebViewAdapterSetup)
            {
                await adapter.Task.WaitAsync(_adapterTimeout);
                ApplyPlatformDefaults(webView);
                (_content as IWebViewAdapterSetup)?.Apply(webView);
            }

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
