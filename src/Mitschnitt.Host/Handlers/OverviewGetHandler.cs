using System.Text.Json;
using Mitschnitt.Core.Bridge;
using Mitschnitt.Core.Overview;

namespace Mitschnitt.Host.Handlers;

/// <summary>Bridge-Anfrage <c>overview.get</c>: Meldungen je Kanal und Stand des Überblicks.</summary>
public sealed class OverviewGetHandler(OverviewReader reader) : IBridgeHandler
{
    public string Type => "overview.get";

    public Task<object?> HandleAsync(JsonElement? payload, CancellationToken cancellationToken) =>
        Task.FromResult<object?>(reader.Get());
}
