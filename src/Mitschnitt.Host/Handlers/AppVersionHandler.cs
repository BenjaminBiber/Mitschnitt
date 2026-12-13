using System.Text.Json;
using Mitschnitt.Core.Bridge;

namespace Mitschnitt.Host.Handlers;

/// <summary>Bridge-Anfrage <c>app.version</c>: Version der App und Betriebssystem (<c>windows</c>, <c>macos</c>, <c>linux</c>).</summary>
public sealed class AppVersionHandler : IBridgeHandler
{
    public string Type => "app.version";

    /// <summary>Kennung des Betriebssystems für die Oberfläche (systemabhängige Beschriftungen).</summary>
    public static string CurrentPlatform =>
        OperatingSystem.IsMacOS() ? "macos" : OperatingSystem.IsWindows() ? "windows" : "linux";

    public Task<object?> HandleAsync(JsonElement? payload, CancellationToken cancellationToken)
    {
        return Task.FromResult<object?>(new { Version = AppVersion.Current, Platform = CurrentPlatform });
    }
}
