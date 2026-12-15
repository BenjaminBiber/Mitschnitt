using System.Text.Json;
using Mitschnitt.Core.Bridge;
using Mitschnitt.Core.Sources;

namespace Mitschnitt.Host.Handlers;

/// <summary>
/// Bridge-Anfrage <c>sources.suggestWithClaude</c> <c>{topic?, channelId?}</c> oder <c>{interestId}</c>: lässt Claude Quellen vorschlagen
/// und liefert sie geprüft als <c>{items}</c>. Angelegt wird nichts.
/// </summary>
public sealed class SourcesSuggestWithClaudeHandler(SourceSuggestionService suggestions) : IBridgeHandler
{
    public string Type => "sources.suggestWithClaude";

    public async Task<object?> HandleAsync(JsonElement? payload, CancellationToken cancellationToken)
    {
        var interestId = BridgePayload.OptionalId(payload, "interestId");
        var topic = interestId is null ? BridgePayload.OptionalText(payload, "topic", SourceSuggestionService.MaxTopicLength) : null;
        var items = await suggestions.SuggestAsync(topic, interestId, cancellationToken, BridgePayload.OptionalId(payload, "channelId")).ConfigureAwait(false);
        return new { Items = items };
    }
}
