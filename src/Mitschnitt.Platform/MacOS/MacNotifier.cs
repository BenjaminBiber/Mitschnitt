using Microsoft.Extensions.Logging;
using Mitschnitt.Core.Abstractions;

namespace Mitschnitt.Platform.MacOS;

/// <summary>
/// Benachrichtigung über <c>osascript</c> (Entscheidung: ohne Apple-Entwicklerkonto, ohne Klickziel). Titel und Text
/// gehen als Argumente an das Skript, nie in den Skripttext.
/// </summary>
public sealed class MacNotifier(IProcessRunner runner, ILogger<MacNotifier> logger) : INotifier
{
    private static readonly TimeSpan _timeout = TimeSpan.FromSeconds(10);

    /// <summary>Argumente für <c>/usr/bin/osascript</c>.</summary>
    public static IReadOnlyList<string> ArgumentsFor(Notification notification)
    {
        ArgumentNullException.ThrowIfNull(notification);
        return
        [
            "-e", "on run argv",
            "-e", "display notification (item 2 of argv) with title \"Mitschnitt\" subtitle (item 1 of argv)",
            "-e", "end run",
            notification.Title,
            notification.Message,
        ];
    }

    /// <inheritdoc />
    public void Show(Notification notification)
    {
        ArgumentNullException.ThrowIfNull(notification);
        _ = Task.Run(() =>
        {
            var run = runner.Run("/usr/bin/osascript", ArgumentsFor(notification), null, _timeout);
            if (!run.Succeeded)
            {
                logger.LogWarning("Benachrichtigung „{Title}“ nicht gezeigt (osascript endete mit {Code}).", notification.Title, run.ExitCode);
            }
        });
    }
}
