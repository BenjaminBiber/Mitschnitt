using Mitschnitt.Core.Abstractions;

namespace Mitschnitt.Host.Tests.Fakes;

/// <summary>Meldet nie Ruhezustand oder Aufwachen.</summary>
public sealed class QuietPowerEvents : IPowerEvents
{
#pragma warning disable CS0067 // Nie ausgelöst: Das System schläft in Tests nicht.
    public event EventHandler? Resumed;

    public event EventHandler? Suspending;
#pragma warning restore CS0067
}
