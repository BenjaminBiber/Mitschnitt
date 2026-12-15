using System.Text.Json;
using Mitschnitt.Core.Bridge;
using Mitschnitt.Core.Channels;

namespace Mitschnitt.Host.Handlers;

/// <summary>Bridge-Anfrage <c>sources.coverage</c>: was jede Quelle je Kanal zuletzt geliefert hat.</summary>
public sealed class SourcesCoverageHandler(CoverageReader reader) : IBridgeHandler
{
    public string Type => "sources.coverage";

    public Task<object?> HandleAsync(JsonElement? payload, CancellationToken cancellationToken) => Task.FromResult<object?>(reader.Get());
}
