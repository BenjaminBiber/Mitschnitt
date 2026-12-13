using System.Text.Json;
using Mitschnitt.Core.Bridge;
using Mitschnitt.Core.Updates;

namespace Mitschnitt.App.Web.Handlers;

/// <summary>Bridge-Anfrage <c>update.check</c>: sucht in den GitHub Releases nach einer neueren Version.</summary>
public sealed class UpdateCheckHandler(UpdateCoordinator updates) : IBridgeHandler
{
    public string Type => "update.check";

    public async Task<object?> HandleAsync(JsonElement? payload, CancellationToken cancellationToken)
    {
        return await updates.CheckAsync(cancellationToken);
    }
}
