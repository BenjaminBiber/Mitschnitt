using System.Text.Json;
using Mitschnitt.Core.Bridge;
using Mitschnitt.Core.Telegram;

namespace Mitschnitt.Host.Handlers;

/// <summary>Bridge-Anfrage <c>telegram.connect</c>: übernimmt den privaten Chat der jüngsten Nachricht an den Bot.</summary>
public sealed class TelegramConnectHandler(TelegramService telegram) : IBridgeHandler
{
    public string Type => "telegram.connect";

    public async Task<object?> HandleAsync(JsonElement? payload, CancellationToken cancellationToken)
    {
        return await telegram.ConnectAsync(cancellationToken).ConfigureAwait(false);
    }
}
