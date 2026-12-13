using Mitschnitt.Core.Abstractions;

namespace Mitschnitt.Host.Tests.Fakes;

/// <summary>Merkt sich Benachrichtigungen.</summary>
public sealed class NullNotifier : INotifier
{
    public List<Notification> Shown { get; } = [];

    public void Show(Notification notification) => Shown.Add(notification);
}
