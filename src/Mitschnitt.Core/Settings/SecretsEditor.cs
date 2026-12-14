using System.Text.Json;
using Mitschnitt.Core.Abstractions;
using Mitschnitt.Core.Bridge;
using Mitschnitt.Core.Sources;

namespace Mitschnitt.Core.Settings;

/// <summary>
/// Bridge-Anfragen <c>secrets.status</c>, <c>secrets.set</c> und <c>secrets.clear</c>: Schlüssel gehen nur Richtung Host;
/// zurück kommt je Dienst nur „hinterlegt ja/nein“ (contracts/webview-bridge.md, research.md › R12).
/// </summary>
public sealed class SecretsEditor(ISecretStore store)
{
    /// <summary>Dienstname des ElevenLabs-Schlüssels.</summary>
    public const string ElevenLabsService = "elevenlabs";

    /// <summary>Dienstname des optionalen GitHub-Tokens.</summary>
    public const string GitHubService = "github";

    /// <summary>Dienstname des Telegram-Bot-Tokens.</summary>
    public const string TelegramService = "telegram";

    /// <summary>Höchstlänge eines Schlüssels.</summary>
    public const int MaxValueLength = 4096;

    private static readonly (string Service, string Label, string Hint)[] _catalog =
    [
        (ElevenLabsService, "ElevenLabs API-Schlüssel", "Für die Stimmen; ohne Schlüssel spricht die Windows-Stimme."),
        (XApiSource.SecretService, "X Bearer-Token", "Für X-Quellen über die X-API; ohne Token nur über die Websuche."),
        (RedditApiSource.ClientIdService, "Reddit Client-ID", "Für Reddit über die API, zusammen mit dem Client-Secret."),
        (RedditApiSource.ClientSecretService, "Reddit Client-Secret", "Für Reddit über die API, zusammen mit der Client-ID."),
        (GitHubService, "GitHub-Token", "Optional, hebt das Abruflimit der GitHub-Suche."),
        (TelegramService, "Telegram-Bot-Token", "Für die Zustellung der Folgen über deinen eigenen Bot (von @BotFather)."),
    ];

    /// <summary>Alle bekannten Schlüssel mit „hinterlegt ja/nein“, in fester Reihenfolge.</summary>
    public IReadOnlyList<SecretEntry> Status()
    {
        return _catalog.Select(c => new SecretEntry(c.Service, c.Label, c.Hint, store.Has(c.Service))).ToList();
    }

    /// <summary>Hinterlegt den Wert aus <c>{service, value}</c>; die Antwort enthält den Wert nicht.</summary>
    /// <exception cref="BridgeException"><c>VALIDATION</c> bei unbekanntem Dienst oder leerem bzw. zu langem Wert.</exception>
    public SecretEntry Set(JsonElement? payload)
    {
        var service = RequireService(payload);
        var value = BridgePayload.RequireString(payload, "value", MaxValueLength);
        if (value.Any(char.IsControl))
        {
            throw new BridgeException(BridgeErrorCodes.Validation, "Der Schlüssel enthält Steuerzeichen.");
        }

        store.Set(service, value);
        return Entry(service);
    }

    /// <summary>Entfernt den Wert zu <c>{service}</c>.</summary>
    /// <exception cref="BridgeException"><c>VALIDATION</c> bei unbekanntem Dienst.</exception>
    public SecretEntry Clear(JsonElement? payload)
    {
        var service = RequireService(payload);
        store.Clear(service);
        return Entry(service);
    }

    private static string RequireService(JsonElement? payload)
    {
        var service = BridgePayload.RequireString(payload, "service", 64);
        return _catalog.Any(c => c.Service == service)
            ? service
            : throw new BridgeException(BridgeErrorCodes.Validation, $"Unbekannter Dienst „{service}“.");
    }

    private SecretEntry Entry(string service) => Status().Single(e => e.Service == service);
}
