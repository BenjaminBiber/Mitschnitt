using System.Text.Json;
using Mitschnitt.Core.Bridge;
using Mitschnitt.Core.Telegram;

namespace Mitschnitt.Host.Handlers;

/// <summary>Bridge-Anfrage <c>telegram.disconnect</c>: vergisst den Chat, der Token bleibt.</summary>
public sealed class TelegramDisconnectHandler(TelegramService telegram) : IBridgeHandler
{
    public string Type => "telegram.disconnect";

    public Task<object?> HandleAsync(JsonElement? payload, CancellationToken cancellationToken)
    {
        return Task.FromResult<object?>(telegram.Disconnect());
    }
}
