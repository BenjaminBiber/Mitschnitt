using System.Text.Json;
using Mitschnitt.Core.Bridge;
using Mitschnitt.Core.Telegram;

namespace Mitschnitt.Host.Handlers;

/// <summary>Bridge-Anfrage <c>telegram.sendEpisode</c> <c>{id}</c>: schickt die Folge erneut an den verbundenen Chat.</summary>
public sealed class TelegramSendEpisodeHandler(TelegramService telegram) : IBridgeHandler
{
    public string Type => "telegram.sendEpisode";

    public async Task<object?> HandleAsync(JsonElement? payload, CancellationToken cancellationToken)
    {
        var id = BridgePayload.RequireId(payload);
        return await telegram.SendEpisodeAsync(id, cancellationToken).ConfigureAwait(false);
    }
}
