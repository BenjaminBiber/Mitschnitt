using Microsoft.Extensions.Logging;
using Mitschnitt.Host.Abstractions;

namespace Mitschnitt.Platform.Common;

/// <summary>
/// Autostart, der nichts anfasst: für Entwicklungsbuilds und einen eigenen Datenordner, damit der Eintrag der echten
/// Installation (unter Windows <c>HKCU\…\Run</c>) unberührt bleibt.
/// </summary>
public sealed class NoLoginItem(ILogger<NoLoginItem> logger) : ILoginItem
{
    /// <inheritdoc />
    public void Apply(bool enabled) =>
        logger.LogDebug("Autostart ({Enabled}) nicht angewandt: Entwicklungsbuild oder eigener Datenordner.", enabled);
}
