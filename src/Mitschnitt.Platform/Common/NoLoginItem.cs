using Microsoft.Extensions.Logging;
using Mitschnitt.Host.Abstractions;

namespace Mitschnitt.Platform.Common;

/// <summary>Kein Autostart; die Einstellung bleibt gespeichert, wirkt aber nicht.</summary>
public sealed class NoLoginItem(ILogger<NoLoginItem> logger) : ILoginItem
{
    /// <inheritdoc />
    public void Apply(bool enabled) =>
        logger.LogDebug("Autostart ({Enabled}) auf diesem System nicht eingerichtet.", enabled);
}
