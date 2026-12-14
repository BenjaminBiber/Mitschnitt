using System.Text.Json;
using Mitschnitt.Core.Bridge;
using Mitschnitt.Core.Telegram;

namespace Mitschnitt.Host.Handlers;

/// <summary>Bridge-Anfrage <c>telegram.profile</c>: setzt Name, Beschreibungen und Bild des Bots.</summary>
public sealed class TelegramProfileHandler(TelegramService telegram) : IBridgeHandler
{
    public string Type => "telegram.profile";

    public async Task<object?> HandleAsync(JsonElement? payload, CancellationToken cancellationToken)
    {
        return await telegram.SetUpProfileAsync(cancellationToken).ConfigureAwait(false);
    }
}
