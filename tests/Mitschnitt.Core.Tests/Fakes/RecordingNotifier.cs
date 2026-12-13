using Mitschnitt.Core.Abstractions;

namespace Mitschnitt.Core.Tests.Fakes;

/// <summary>Merkt sich alle Benachrichtigungen.</summary>
public sealed class RecordingNotifier : INotifier
{
    public List<Notification> Shown { get; } = [];

    public void Show(Notification notification) => Shown.Add(notification);
}
