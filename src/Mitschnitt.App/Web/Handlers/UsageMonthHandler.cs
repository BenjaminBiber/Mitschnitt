using System.Text.Json;
using Mitschnitt.Core.Bridge;
using Mitschnitt.Core.Usage;

namespace Mitschnitt.App.Web.Handlers;

/// <summary>Bridge-Anfrage <c>usage.month</c> <c>{month?}</c>: Claude je Lauf und Schritt, ElevenLabs und X gegen Limit.</summary>
public sealed class UsageMonthHandler(UsageMonthReader usage) : IBridgeHandler
{
    public string Type => "usage.month";

    public Task<object?> HandleAsync(JsonElement? payload, CancellationToken cancellationToken)
    {
        return Task.FromResult<object?>(usage.Get(BridgePayload.OptionalMonth(payload)));
    }
}
