using Mitschnitt.Core.Abstractions;

namespace Mitschnitt.Platform.Common;

/// <summary>
/// Keine Energieereignisse. Der Zeitplan prüft ohnehin jede Minute und holt verpasste Termine nach; die Ereignisse
/// beschleunigen das nur (research.md › Zeitplan).
/// </summary>
public sealed class NoPowerEvents : IPowerEvents
{
    /// <inheritdoc />
    public event EventHandler? Resumed
    {
        add { }
        remove { }
    }

    /// <inheritdoc />
    public event EventHandler? Suspending
    {
        add { }
        remove { }
    }
}
