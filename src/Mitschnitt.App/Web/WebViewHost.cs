using System.Diagnostics;
using System.IO;
using Microsoft.Extensions.Logging;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;
using Mitschnitt.Core.Bridge;
using Mitschnitt.Core.Hosting;

namespace Mitschnitt.App.Web;

/// <summary>
/// Richtet die WebView2 ein: <c>https://app.mitschnitt.invalid/</c> → <c>wwwroot</c>,
/// <c>https://media.mitschnitt.invalid/</c> → Medienordner, Bridge mit Herkunftsprüfung (research.md › R13,
/// contracts/webview-bridge.md). Navigationen außerhalb der App werden abgebrochen; Weblinks öffnen im Browser.
/// </summary>
public sealed class WebViewHost
{
    private readonly AppPaths _paths;
    private readonly BridgeDispatcher _dispatcher;
    private readonly ILogger<WebViewHost> _logger;
    private CoreWebView2? _core;

    public WebViewHost(AppPaths paths, BridgeDispatcher dispatcher, ILogger<WebViewHost> logger)
    {
        _paths = paths;
        _dispatcher = dispatcher;
        _logger = logger;
    }

    /// <summary>Ordner der gebündelten Oberfläche neben der EXE.</summary>
    public static string WwwRoot => Path.Combine(AppContext.BaseDirectory, "Web", "wwwroot");

    /// <summary>Startet die WebView2 und lädt die Oberfläche. Nur auf dem UI-Thread aufrufen.</summary>
    public async Task InitializeAsync(WebView2 webView)
    {
        if (_core is not null)
        {
            return;
        }

        var environment = await CoreWebView2Environment.CreateAsync(userDataFolder: _paths.WebView);
        await webView.EnsureCoreWebView2Async(environment);
        var core = webView.CoreWebView2;

        var settings = core.Settings;
        settings.IsWebMessageEnabled = true;
        settings.AreHostObjectsAllowed = false;
        settings.IsStatusBarEnabled = false;
        settings.IsGeneralAutofillEnabled = false;
        settings.IsPasswordAutosaveEnabled = false;
#if DEBUG
        settings.AreDevToolsEnabled = true;
        settings.AreDefaultContextMenusEnabled = true;
#else
        settings.AreDevToolsEnabled = false;
        settings.AreDefaultContextMenusEnabled = false;
#endif

        core.SetVirtualHostNameToFolderMapping(BridgeOrigins.AppHost, WwwRoot, CoreWebView2HostResourceAccessKind.DenyCors);
        core.SetVirtualHostNameToFolderMapping(BridgeOrigins.MediaHost, _paths.Media, CoreWebView2HostResourceAccessKind.DenyCors);

        core.NavigationStarting += OnNavigationStarting;
        core.NewWindowRequested += OnNewWindowRequested;
        core.WebMessageReceived += OnWebMessageReceived;
        _core = core;

        _logger.LogInformation("WebView2 {Version} bereit, lade {Url}.", environment.BrowserVersionString, BridgeOrigins.AppStartUrl);
        core.Navigate(BridgeOrigins.AppStartUrl);
    }

    /// <summary>Schickt ein Ereignis an die Oberfläche; ohne geladene WebView geht es verloren. Nur auf dem UI-Thread.</summary>
    public void PostEvent(string type, object? payload)
    {
        if (_core is null)
        {
            _logger.LogDebug("Bridge-Ereignis {Type} verworfen, WebView noch nicht geladen.", type);
            return;
        }

        _core.PostWebMessageAsJson(BridgeDispatcher.CreateEvent(type, payload));
    }

    private void OnNavigationStarting(object? sender, CoreWebView2NavigationStartingEventArgs e)
    {
        if (BridgeOrigins.IsAppSource(e.Uri))
        {
            return;
        }

        e.Cancel = true;
        OpenExternalOrIgnore(e.Uri);
    }

    private void OnNewWindowRequested(object? sender, CoreWebView2NewWindowRequestedEventArgs e)
    {
        e.Handled = true;
        OpenExternalOrIgnore(e.Uri);
    }

    private async void OnWebMessageReceived(object? sender, CoreWebView2WebMessageReceivedEventArgs e)
    {
        if (!BridgeOrigins.IsAppSource(e.Source))
        {
            _logger.LogWarning("Bridge-Nachricht von fremder Herkunft {Source} ignoriert.", e.Source);
            return;
        }

        try
        {
            var response = await _dispatcher.DispatchAsync(e.WebMessageAsJson, CancellationToken.None);
            if (response is not null)
            {
                _core?.PostWebMessageAsJson(response);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Bridge-Nachricht konnte nicht verarbeitet werden.");
        }
    }

    private void OpenExternalOrIgnore(string url)
    {
        if (!BridgeOrigins.IsExternalWebUrl(url))
        {
            _logger.LogWarning("Navigation nach {Url} blockiert.", url);
            return;
        }

        try
        {
            Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Link {Url} konnte nicht im Browser geöffnet werden.", url);
        }
    }
}
