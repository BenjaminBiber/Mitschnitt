using Microsoft.Extensions.Logging;
using Mitschnitt.Core.Abstractions;

namespace Mitschnitt.Platform.Common;

/// <summary>Schreibt Benachrichtigungen nur ins Log; für Hüllen ohne Benachrichtigungsweg.</summary>
public sealed class LogNotifier(ILogger<LogNotifier> logger) : INotifier
{
    /// <inheritdoc />
    public void Show(Notification notification)
    {
        ArgumentNullException.ThrowIfNull(notification);
        logger.LogInformation("Benachrichtigung „{Title}“ nicht gezeigt (kein Benachrichtigungsweg).", notification.Title);
    }
}
