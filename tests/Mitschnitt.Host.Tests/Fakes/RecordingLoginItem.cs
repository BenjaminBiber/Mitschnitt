using Mitschnitt.Host.Abstractions;

namespace Mitschnitt.Host.Tests.Fakes;

/// <summary>Merkt sich den Autostart-Zustand.</summary>
public sealed class RecordingLoginItem : ILoginItem
{
    public bool? Enabled { get; private set; }

    public void Apply(bool enabled) => Enabled = enabled;
}
