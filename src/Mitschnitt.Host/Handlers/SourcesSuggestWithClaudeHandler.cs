using System.Text.Json;
using Mitschnitt.Core.Bridge;
using Mitschnitt.Core.Sources;

namespace Mitschnitt.Host.Handlers;

/// <summary>
/// Bridge-Anfrage <c>sources.suggestWithClaude</c> <c>{topic}</c> oder <c>{interestId}</c>: lässt Claude Quellen vorschlagen
/// und liefert sie geprüft als <c>{items}</c>. Angelegt wird nichts.
/// </summary>
public sealed class SourcesSuggestWithClaudeHandler(SourceSuggestionService suggestions) : IBridgeHandler
{
    public string Type => "sources.suggestWithClaude";

    public async Task<object?> HandleAsync(JsonElement? payload, CancellationToken cancellationToken)
    {
        long? interestId = payload is { ValueKind: JsonValueKind.Object } body
            && body.TryGetProperty("interestId", out var field) && field.ValueKind != JsonValueKind.Null
                ? BridgePayload.RequireId(payload, "interestId")
                : null;
        var topic = interestId is null ? BridgePayload.OptionalText(payload, "topic", SourceSuggestionService.MaxTopicLength) : null;
        var items = await suggestions.SuggestAsync(topic, interestId, cancellationToken).ConfigureAwait(false);
        return new { Items = items };
    }
}
