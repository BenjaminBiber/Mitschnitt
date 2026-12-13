#if MITSCHNITT_WINDOWS
using Avalonia.Controls;
using Avalonia.Platform;
using Microsoft.Web.WebView2.Core;

namespace Mitschnitt.Desktop.Shell;

/// <summary>Dieselben WebView2-Einstellungen wie <c>WebViewHost</c> der WPF-App.</summary>
internal static class WebView2Defaults
{
    /// <summary>Setzt die Einstellungen, wenn hinter <paramref name="webView"/> ein WebView2 steckt.</summary>
    public static bool TryApply(NativeWebView webView, bool debug)
    {
        if (webView.TryGetPlatformHandle() is not IWindowsWebView2PlatformHandle handle || handle.CoreWebView2 == IntPtr.Zero)
        {
            return false;
        }

        var settings = CoreWebView2.CreateFromComICoreWebView2(handle.CoreWebView2).Settings;
        settings.AreHostObjectsAllowed = false;
        settings.IsStatusBarEnabled = false;
        settings.IsGeneralAutofillEnabled = false;
        settings.IsPasswordAutosaveEnabled = false;
        settings.AreDevToolsEnabled = debug;
        settings.AreDefaultContextMenusEnabled = debug;
        return true;
    }
}
#endif
