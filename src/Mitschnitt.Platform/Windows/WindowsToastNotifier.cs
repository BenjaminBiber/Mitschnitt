using Microsoft.Extensions.Logging;
using Microsoft.Win32;
using Mitschnitt.Core.Abstractions;
using Mitschnitt.Host.Abstractions;
using Mitschnitt.Platform.Common;
using Windows.Data.Xml.Dom;
using Windows.UI.Notifications;
using Notification = Mitschnitt.Core.Abstractions.Notification;

namespace Mitschnitt.Platform.Windows;

/// <summary>
/// Benachrichtigung als Windows-Toast ohne WPF-Tray (docs/plan-mac-windows.md › Schritt 8). Die App meldet ihre
/// AppUserModelID unter <c>HKCU\Software\Classes\AppUserModelId</c> an (wie es unverpackte Apps tun) und zeigt Toasts über
/// WinRT. Ein Klick wird nur gemeldet, solange die App läuft; sie läuft als Tray-App ohnehin dauerhaft. Ohne COM-Aktivator:
/// ein Klick bei beendeter App startet sie nicht.
/// </summary>
public sealed class WindowsToastNotifier : INotifier, INotificationNavigation
{
    /// <summary>AppUserModelID von Mitschnitt; zugleich Bündel-ID auf dem Mac.</summary>
    public const string AppUserModelId = "de.benjaminbiber.mitschnitt";

    private const int KeptToasts = 8;
    private readonly string? _iconPath;
    private readonly ILogger<WindowsToastNotifier> _logger;
    private readonly Queue<ToastNotification> _shown = new();
    private readonly Lock _lock = new();
    private ToastNotifier? _notifier;
    private bool _failed;

    /// <param name="iconPath">PNG für den Absender im Toast, oder <c>null</c>.</param>
    /// <param name="logger">Log.</param>
    public WindowsToastNotifier(string? iconPath, ILogger<WindowsToastNotifier> logger)
    {
        _iconPath = iconPath;
        _logger = logger;
    }

    public event EventHandler<string?>? NavigateRequested;

    public void Show(Notification notification)
    {
        ArgumentNullException.ThrowIfNull(notification);
        lock (_lock)
        {
            try
            {
                var notifier = Notifier();
                if (notifier is null)
                {
                    _logger.LogInformation("Benachrichtigung (ohne Toast): {Title} – {Message}", notification.Title, notification.Message);
                    return;
                }

                var xml = new XmlDocument();
                xml.LoadXml(ToastXml.For(notification));
                var toast = new ToastNotification(xml);
                var route = notification.Route;
                toast.Activated += (_, _) => NavigateRequested?.Invoke(this, route);
                toast.Failed += (_, args) => _logger.LogWarning(
                    "Toast „{Title}“ nicht gezeigt: 0x{Code:X8}.", notification.Title, args.ErrorCode?.HResult ?? 0);

                // Ohne Verweis sammelt der GC den Toast samt Klick-Handler ein, bevor jemand klickt.
                _shown.Enqueue(toast);
                while (_shown.Count > KeptToasts)
                {
                    _shown.Dequeue();
                }

                notifier.Show(toast);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Benachrichtigung „{Title}“ konnte nicht gezeigt werden.", notification.Title);
            }
        }
    }

    private ToastNotifier? Notifier()
    {
        if (_notifier is not null || _failed)
        {
            return _notifier;
        }

        try
        {
            Register();
            _notifier = ToastNotificationManager.CreateToastNotifier(AppUserModelId);
        }
        catch (Exception ex)
        {
            _failed = true;
            _logger.LogWarning(ex, "Windows-Toasts sind nicht verfügbar; Benachrichtigungen stehen nur im Log.");
        }

        return _notifier;
    }

    /// <summary>Name und Symbol, unter denen Windows die Toasts zeigt.</summary>
    private void Register()
    {
        using var key = Registry.CurrentUser.CreateSubKey($@"Software\Classes\AppUserModelId\{AppUserModelId}");
        key.SetValue("DisplayName", "Mitschnitt");
        if (_iconPath is not null && File.Exists(_iconPath))
        {
            key.SetValue("IconUri", _iconPath);
        }
    }
}
