using System.Text.Json;
using Mitschnitt.Core.Bridge;
using Mitschnitt.Core.Sources;

namespace Mitschnitt.Host.Handlers;

/// <summary>
/// Bridge-Anfrage <c>sources.addMany</c> <c>{items:[{type, value, label?, isShowcaseSource?, channelIds?}]}</c>: legt die noch
/// fehlenden Quellen an und liefert <c>{added, skipped}</c>.
/// </summary>
public sealed class SourcesAddManyHandler(SourceCatalog catalog) : IBridgeHandler
{
    /// <summary>Höchstzahl der Einträge je Anfrage.</summary>
    public const int MaxItems = 200;

    public string Type => "sources.addMany";

    public Task<object?> HandleAsync(JsonElement? payload, CancellationToken cancellationToken)
    {
        if (payload is not { ValueKind: JsonValueKind.Object } body
            || !body.TryGetProperty("items", out var items) || items.ValueKind != JsonValueKind.Array)
        {
            throw new BridgeException(BridgeErrorCodes.Validation, "„items“ muss eine Liste sein.");
        }

        if (items.GetArrayLength() > MaxItems)
        {
            throw new BridgeException(BridgeErrorCodes.Validation, $"Höchstens {MaxItems} Quellen auf einmal.");
        }

        var candidates = items.EnumerateArray().Select(item => new SourceCandidate(
            BridgePayload.OptionalString(item, "type"),
            BridgePayload.OptionalString(item, "value"),
            BridgePayload.OptionalString(item, "label"),
            BridgePayload.OptionalBool(item, "isShowcaseSource"),
            BridgePayload.OptionalIds(item, "channelIds"))).ToList();
        return Task.FromResult<object?>(catalog.AddMany(candidates));
    }
}
