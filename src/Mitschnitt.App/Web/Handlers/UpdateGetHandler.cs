using System.Text.Json;
using Mitschnitt.Core.Bridge;
using Mitschnitt.Core.Updates;

namespace Mitschnitt.App.Web.Handlers;

/// <summary>Bridge-Anfrage <c>update.get</c>: Stand des Update-Vorgangs (Version, gefundenes Update, Fortschritt).</summary>
public sealed class UpdateGetHandler(UpdateCoordinator updates) : IBridgeHandler
{
    public string Type => "update.get";

    public Task<object?> HandleAsync(JsonElement? payload, CancellationToken cancellationToken)
    {
        return Task.FromResult<object?>(updates.State);
    }
}
