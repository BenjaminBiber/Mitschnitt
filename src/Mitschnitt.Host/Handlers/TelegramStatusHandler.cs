using System.Text.Json;
using Mitschnitt.Core.Bridge;
using Mitschnitt.Core.Telegram;

namespace Mitschnitt.Host.Handlers;

/// <summary>Bridge-Anfrage <c>telegram.status</c>: Token hinterlegt, Chat verbunden, Schalter; nie der Token.</summary>
public sealed class TelegramStatusHandler(TelegramService telegram) : IBridgeHandler
{
    public string Type => "telegram.status";

    public Task<object?> HandleAsync(JsonElement? payload, CancellationToken cancellationToken)
    {
        return Task.FromResult<object?>(telegram.Status());
    }
}
