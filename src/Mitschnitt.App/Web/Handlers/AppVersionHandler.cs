using System.Text.Json;
using Mitschnitt.Core.Bridge;

namespace Mitschnitt.App.Web.Handlers;

/// <summary>Bridge-Anfrage <c>app.version</c>: Version der App.</summary>
public sealed class AppVersionHandler : IBridgeHandler
{
    public string Type => "app.version";

    public Task<object?> HandleAsync(JsonElement? payload, CancellationToken cancellationToken)
    {
        return Task.FromResult<object?>(new { Version = AppVersion.Current });
    }
}
