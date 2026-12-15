using System.Text.Json;
using Mitschnitt.Core.Bridge;
using Mitschnitt.Core.Sources;

namespace Mitschnitt.Host.Handlers;

/// <summary>
/// Bridge-Anfrage <c>sources.suggestions</c> <c>{channelId?}</c>: Quellenvorschläge aus dem Themenkatalog für die gewählten
/// Themen, je Vorschlag mit <c>exists</c>.
/// </summary>
public sealed class SourcesSuggestionsHandler(SourceSuggestions suggestions) : IBridgeHandler
{
    public string Type => "sources.suggestions";

    public Task<object?> HandleAsync(JsonElement? payload, CancellationToken cancellationToken)
    {
        return Task.FromResult<object?>(new { Items = suggestions.List(BridgePayload.OptionalId(payload, "channelId")) });
    }
}
