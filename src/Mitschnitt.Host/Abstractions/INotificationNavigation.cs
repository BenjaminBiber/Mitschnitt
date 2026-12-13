namespace Mitschnitt.Host.Abstractions;

/// <summary>
/// Klick auf eine Systembenachrichtigung (Windows-Toast). Die Hülle zeigt das Fenster und schickt <c>navigate</c> mit der
/// Route der Benachrichtigung; auf dem Mac gibt es kein Klickziel und keine Implementierung.
/// </summary>
public interface INotificationNavigation
{
    /// <summary>Argument ist die Route der angeklickten Benachrichtigung oder <c>null</c>.</summary>
    event EventHandler<string?>? NavigateRequested;
}
