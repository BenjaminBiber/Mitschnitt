using Mitschnitt.Host.Abstractions;

namespace Mitschnitt.Platform.Common;

/// <summary>Kein Dock (Windows): nichts zu tun.</summary>
public sealed class NoDockIcon : IDockIcon
{
    /// <inheritdoc />
    public void SetVisible(bool visible)
    {
    }
}
