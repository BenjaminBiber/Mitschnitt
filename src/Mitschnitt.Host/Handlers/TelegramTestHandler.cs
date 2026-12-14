using System.Text.Json;
using Mitschnitt.Core.Bridge;
using Mitschnitt.Core.Telegram;

namespace Mitschnitt.Host.Handlers;

/// <summary>Bridge-Anfrage <c>telegram.test</c>: schickt eine Testnachricht in den verbundenen Chat.</summary>
public sealed class TelegramTestHandler(TelegramService telegram) : IBridgeHandler
{
    public string Type => "telegram.test";

    public async Task<object?> HandleAsync(JsonElement? payload, CancellationToken cancellationToken)
    {
        return await telegram.SendTestAsync(cancellationToken).ConfigureAwait(false);
    }
}
