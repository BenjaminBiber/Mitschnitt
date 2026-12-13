#if MITSCHNITT_WINDOWS
using Avalonia.Controls;
using Avalonia.Platform;
using Microsoft.Extensions.Logging;
using Microsoft.Web.WebView2.Core;
using Mitschnitt.Core.Bridge;
using Mitschnitt.Core.Episodes;
using Mitschnitt.Host.Content;

namespace Mitschnitt.Desktop.Content;

/// <summary>
/// Inhaltsquelle ohne Port: <c>https://app.mitschnitt.invalid/</c> → <c>wwwroot</c> und
/// <c>https://media.mitschnitt.invalid/</c> → Medienordner, gesetzt über das WebView2 hinter dem Avalonia-WebView
/// (<see cref="IWindowsWebView2PlatformHandle"/>), wie <c>WebViewHost</c> der WPF-App. Nur per Schalter
/// (<see cref="WebViewContentModes.Variable"/>), bis der Weg unter Windows geprüft ist.
/// </summary>
public sealed class FolderMappedContent : IContentSource, IWebViewAdapterSetup
{
    private readonly string _wwwRoot;
    private readonly string _media;
    private readonly ILogger<FolderMappedContent> _logger;
    private CoreWebView2? _core;

    public FolderMappedContent(string wwwRoot, string media, ILogger<FolderMappedContent> logger)
    {
        _wwwRoot = wwwRoot;
        _media = media;
        _logger = logger;
    }

    public Uri Origin { get; } = new("https://" + BridgeOrigins.AppHost);

    public Uri StartUrl { get; } = new(BridgeOrigins.AppStartUrl);

    public string MediaBase => MediaUrl.DefaultBase;

    public bool IsStarted { get; private set; }

    public Task StartAsync(CancellationToken cancellationToken)
    {
        IsStarted = true;
        return Task.CompletedTask;
    }

    public void Apply(NativeWebView webView)
    {
        ArgumentNullException.ThrowIfNull(webView);
        if (webView.TryGetPlatformHandle() is not IWindowsWebView2PlatformHandle handle || handle.CoreWebView2 == IntPtr.Zero)
        {
            throw new InvalidOperationException("Das WebView ist kein WebView2; die Ordnerzuordnung geht nur damit.");
        }

        var core = CoreWebView2.CreateFromComICoreWebView2(handle.CoreWebView2);
        core.SetVirtualHostNameToFolderMapping(BridgeOrigins.AppHost, _wwwRoot, CoreWebView2HostResourceAccessKind.DenyCors);
        core.SetVirtualHostNameToFolderMapping(BridgeOrigins.MediaHost, _media, CoreWebView2HostResourceAccessKind.DenyCors);
        _core = core;
        _logger.LogInformation("Ordnerzuordnung gesetzt: {App} → {WwwRoot}, {Media} → {MediaFolder}.",
            BridgeOrigins.AppHost, _wwwRoot, BridgeOrigins.MediaHost, _media);
    }

    public ValueTask DisposeAsync()
    {
        _core = null;
        return ValueTask.CompletedTask;
    }
}
#endif
