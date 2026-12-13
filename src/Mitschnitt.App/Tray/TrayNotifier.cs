using System.Windows;
using H.NotifyIcon.Core;
using Microsoft.Extensions.Logging;
using Mitschnitt.Core.Abstractions;

namespace Mitschnitt.App.Tray;

/// <summary>
/// Benachrichtigungen über das Tray-Icon (research.md › R13). Ein Klick meldet die Route der zuletzt
/// gezeigten Benachrichtigung über <see cref="NavigateRequested"/>; die App zeigt das Fenster und sendet <c>navigate</c>.
/// </summary>
public sealed class TrayNotifier : INotifier
{
    private readonly TrayIconService _tray;
    private readonly ILogger<TrayNotifier> _logger;
    private string? _lastRoute;

    public TrayNotifier(TrayIconService tray, ILogger<TrayNotifier> logger)
    {
        _tray = tray;
        _logger = logger;
        _tray.NotificationClicked += (_, _) => NavigateRequested?.Invoke(this, _lastRoute);
    }

    /// <summary>Klick auf eine Benachrichtigung; Argument ist deren Route oder <c>null</c>.</summary>
    public event EventHandler<string?>? NavigateRequested;

    public void Show(Notification notification)
    {
        ArgumentNullException.ThrowIfNull(notification);
        Application.Current?.Dispatcher.BeginInvoke(() =>
        {
            _lastRoute = notification.Route;
            var icon = notification.IsError ? NotificationIcon.Error : NotificationIcon.Info;
            if (!_tray.ShowNotification(notification.Title, notification.Message, icon))
            {
                _logger.LogWarning("Benachrichtigung „{Title}“ nicht gezeigt: Tray-Icon fehlt.", notification.Title);
            }
        });
    }
}
