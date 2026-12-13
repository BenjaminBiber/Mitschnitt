namespace Mitschnitt.Core.Abstractions;

/// <summary>Benachrichtigungen im Infobereich (contracts/ui-contract.md › Benachrichtigungen).</summary>
public interface INotifier
{
    /// <summary>Zeigt die Benachrichtigung; ein Klick öffnet die App bei <see cref="Notification.Route"/>.</summary>
    void Show(Notification notification);
}
