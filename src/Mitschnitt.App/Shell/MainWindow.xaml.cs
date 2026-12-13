using System.ComponentModel;
using System.Windows;
using Microsoft.Extensions.Logging;
using Mitschnitt.App.Web;

namespace Mitschnitt.App.Shell;

/// <summary>Hauptfenster mit einer WebView2. Schließen versteckt nur; Beenden geht über das Tray-Menü.</summary>
public partial class MainWindow : Window
{
    private readonly WebViewHost _webViewHost;
    private readonly ILogger<MainWindow> _logger;
    private bool _allowClose;

    public MainWindow(WebViewHost webViewHost, ILogger<MainWindow> logger)
    {
        _webViewHost = webViewHost;
        _logger = logger;
        InitializeComponent();
        Loaded += OnLoaded;
    }

    /// <summary>Zeigt das Fenster und holt es in den Vordergrund.</summary>
    public void ShowAndActivate()
    {
        if (!IsVisible)
        {
            Show();
        }

        if (WindowState == WindowState.Minimized)
        {
            WindowState = WindowState.Normal;
        }

        Activate();
        Topmost = true;
        Topmost = false;
        Focus();
    }

    /// <summary>Schließt das Fenster wirklich (beim Beenden der App).</summary>
    public void CloseForExit()
    {
        _allowClose = true;
        Close();
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        if (!_allowClose)
        {
            e.Cancel = true;
            Hide();
        }

        base.OnClosing(e);
    }

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        Loaded -= OnLoaded;
        try
        {
            await _webViewHost.InitializeAsync(WebView);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "WebView2 konnte nicht gestartet werden.");
            WebView.Visibility = Visibility.Collapsed;
            ErrorText.Text = "Die Oberfläche konnte nicht geladen werden. Ist die Microsoft-Edge-WebView2-Runtime installiert? "
                + "Details stehen im Log unter %AppData%\\Mitschnitt\\logs.";
            ErrorText.Visibility = Visibility.Visible;
        }
    }
}
