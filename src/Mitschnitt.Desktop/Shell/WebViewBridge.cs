using System.Text.Json;
using Avalonia.Controls;
using Microsoft.Extensions.Logging;
using Mitschnitt.Core.Bridge;
using Mitschnitt.Host.Content;

namespace Mitschnitt.Desktop.Shell;

/// <summary>
/// Bridge zwischen NativeWebView und <see cref="BridgeDispatcher"/> (plan-mac-windows.md › 4.3,
/// contracts/webview-bridge.md › Transport). Web → Host über <c>invokeCSharpAction</c>; Host → Web über den Aufruf
/// von <c>window.__mitschnittReceive</c> mit der Nachricht als JSON-Zeichenkette. Navigationen außerhalb des eigenen
/// Ursprungs werden abgebrochen, Weblinks öffnen im Browser.
/// </summary>
public sealed class WebViewBridge
{
    /// <summary>Empfangsfunktion der Oberfläche (<c>HOST_RECEIVE</c> in <c>js/bridge.js</c>).</summary>
    public const string ReceiveFunction = "window.__mitschnittReceive";

    private readonly BridgeDispatcher _dispatcher;
    private readonly IContentSource _content;
    private readonly ILogger<WebViewBridge> _logger;
    private NativeWebView? _webView;

    public WebViewBridge(BridgeDispatcher dispatcher, IContentSource content, ILogger<WebViewBridge> logger)
    {
        _dispatcher = dispatcher;
        _content = content;
        _logger = logger;
    }

    /// <summary>
    /// Skript, das <paramref name="json"/> an die Oberfläche übergibt. Die Nachricht steht nur als JSON-Zeichenkette
    /// darin (Sonderzeichen als <c>\uXXXX</c>), nie als Code.
    /// </summary>
    public static string ReceiveScript(string json) => $"{ReceiveFunction}({JsonSerializer.Serialize(json)})";

    /// <summary>Verbindet das WebView; nur einmal und auf dem UI-Thread.</summary>
    public void Attach(NativeWebView webView)
    {
        ArgumentNullException.ThrowIfNull(webView);
        if (_webView is not null)
        {
            return;
        }

        webView.WebMessageReceived += OnWebMessageReceived;
        webView.NavigationStarted += OnNavigationStarted;
        webView.NewWindowRequested += OnNewWindowRequested;
        _webView = webView;
    }

    /// <summary>Schickt ein Ereignis an die Oberfläche; ohne geladenes WebView geht es verloren. Nur auf dem UI-Thread.</summary>
    public void PostEvent(string type, object? payload)
    {
        if (_webView is null)
        {
            _logger.LogDebug("Bridge-Ereignis {Type} verworfen, WebView noch nicht geladen.", type);
            return;
        }

        Send(BridgeDispatcher.CreateEvent(type, payload));
    }

    private async void OnWebMessageReceived(object? sender, WebMessageReceivedEventArgs e)
    {
        try
        {
            var response = await _dispatcher.DispatchAsync(e.Body ?? string.Empty, CancellationToken.None);
            if (response is not null)
            {
                Send(response);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Bridge-Nachricht konnte nicht verarbeitet werden.");
        }
    }

    private void OnNavigationStarted(object? sender, WebViewNavigationStartingEventArgs e)
    {
        var url = e.Request?.ToString();
        if (url == "about:blank" || BridgeOrigins.IsSameOrigin(url, _content.Origin))
        {
            return;
        }

        e.Cancel = true;
        OpenExternalOrIgnore(url);
    }

    private void OnNewWindowRequested(object? sender, WebViewNewWindowRequestedEventArgs e)
    {
        e.Handled = true;
        OpenExternalOrIgnore(e.Request?.ToString());
    }

    private void Send(string json)
    {
        if (_webView is null)
        {
            return;
        }

        _ = SendAsync(_webView, json);
    }

    private async Task SendAsync(NativeWebView webView, string json)
    {
        try
        {
            await webView.InvokeScript(ReceiveScript(json));
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Nachricht an die Oberfläche nicht zugestellt.");
        }
    }

    private async void OpenExternalOrIgnore(string? url)
    {
        if (!BridgeOrigins.IsExternalWebUrl(url) || _webView is null)
        {
            _logger.LogWarning("Navigation nach {Url} blockiert.", url);
            return;
        }

        try
        {
            var launcher = TopLevel.GetTopLevel(_webView)?.Launcher;
            if (launcher is null || !await launcher.LaunchUriAsync(new Uri(url!)))
            {
                _logger.LogWarning("Link {Url} konnte nicht im Browser geöffnet werden.", url);
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Link {Url} konnte nicht im Browser geöffnet werden.", url);
        }
    }
}
