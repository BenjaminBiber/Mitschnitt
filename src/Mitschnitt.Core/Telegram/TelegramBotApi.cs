using System.Globalization;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Mitschnitt.Core.Telegram;

/// <summary>
/// Telegram Bot API über HTTPS (research.md › R15). Der Token steckt nur im Pfad der Anfrage; Meldungen nennen nie den
/// Token und keine Ausnahme-Texte von <see cref="HttpClient"/>, nur HTTP-Status und die Beschreibung von Telegram.
/// Antwortet Telegram mit 429, wird einmal nach der genannten Wartezeit (höchstens 30 Sekunden) wiederholt.
/// </summary>
public sealed class TelegramBotApi(HttpClient http, Func<string?> token, Func<TimeSpan, CancellationToken, Task>? delay = null) : ITelegramApi
{
    /// <summary>Basisadresse der Bot API.</summary>
    public static readonly Uri BaseAddress = new("https://api.telegram.org/");

    private static readonly TimeSpan _maxRetryAfter = TimeSpan.FromSeconds(30);

    private readonly Func<TimeSpan, CancellationToken, Task> _delay = delay ?? Task.Delay;

    /// <inheritdoc />
    public async Task<TelegramBot> GetMeAsync(CancellationToken cancellationToken)
    {
        var result = await CallAsync("getMe", () => new HttpRequestMessage(HttpMethod.Get, Uri("getMe")), cancellationToken).ConfigureAwait(false);
        var id = result.ValueKind == JsonValueKind.Object && result.TryGetProperty("id", out var value) && value.TryGetInt64(out var number)
            ? number
            : 0;
        return new TelegramBot(Text(result, "username") ?? "", Text(result, "first_name") ?? "", id);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<TelegramUpdate>> GetUpdatesAsync(long? offset, CancellationToken cancellationToken)
    {
        var body = new JsonObject { ["timeout"] = 0, ["allowed_updates"] = new JsonArray("message") };
        if (offset is { } value)
        {
            body["offset"] = value;
        }

        var result = await CallAsync("getUpdates", () => Post("getUpdates", body), cancellationToken).ConfigureAwait(false);
        return ParseUpdates(result);
    }

    /// <inheritdoc />
    public Task SendMessageAsync(long chatId, string html, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(html);
        var body = new JsonObject
        {
            ["chat_id"] = chatId,
            ["text"] = html,
            ["parse_mode"] = "HTML",
            ["link_preview_options"] = new JsonObject { ["is_disabled"] = true },
        };
        return CallAsync("sendMessage", () => Post("sendMessage", body), cancellationToken);
    }

    /// <inheritdoc />
    public Task SendAudioAsync(long chatId, TelegramAudio audio, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(audio);
        return CallAsync("sendAudio", () =>
        {
            var form = new MultipartFormDataContent
            {
                { new StringContent(chatId.ToString(CultureInfo.InvariantCulture)), "chat_id" },
                { new StringContent(audio.Title), "title" },
                { new StringContent(audio.Performer), "performer" },
            };
            if (audio.DurationSeconds is { } seconds)
            {
                form.Add(new StringContent(seconds.ToString(CultureInfo.InvariantCulture)), "duration");
            }

            if (!string.IsNullOrWhiteSpace(audio.CaptionHtml))
            {
                form.Add(new StringContent(audio.CaptionHtml), "caption");
                form.Add(new StringContent("HTML"), "parse_mode");
            }

            var file = new StreamContent(File.OpenRead(audio.FilePath));
            file.Headers.ContentType = new MediaTypeHeaderValue("audio/mpeg");
            form.Add(file, "audio", audio.FileName);
            return new HttpRequestMessage(HttpMethod.Post, Uri("sendAudio")) { Content = form };
        }, cancellationToken);
    }

    /// <inheritdoc />
    public Task SetMyNameAsync(string name, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        var body = new JsonObject { ["name"] = name };
        return CallAsync("setMyName", () => Post("setMyName", body), cancellationToken);
    }

    /// <inheritdoc />
    public async Task<string> GetMyDescriptionAsync(bool isShort, CancellationToken cancellationToken)
    {
        var method = isShort ? "getMyShortDescription" : "getMyDescription";
        var result = await CallAsync(method, () => Post(method, new JsonObject()), cancellationToken).ConfigureAwait(false);
        return Text(result, isShort ? "short_description" : "description") ?? "";
    }

    /// <inheritdoc />
    public Task SetMyDescriptionAsync(string text, bool isShort, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(text);
        var method = isShort ? "setMyShortDescription" : "setMyDescription";
        var body = new JsonObject { [isShort ? "short_description" : "description"] = text };
        return CallAsync(method, () => Post(method, body), cancellationToken);
    }

    /// <inheritdoc />
    public async Task<int> CountProfilePhotosAsync(long userId, CancellationToken cancellationToken)
    {
        var body = new JsonObject { ["user_id"] = userId, ["limit"] = 1 };
        var result = await CallAsync("getUserProfilePhotos", () => Post("getUserProfilePhotos", body), cancellationToken).ConfigureAwait(false);
        return result.ValueKind == JsonValueKind.Object && result.TryGetProperty("total_count", out var count) && count.TryGetInt32(out var value)
            ? value
            : 0;
    }

    /// <inheritdoc />
    public Task SetMyProfilePhotoAsync(byte[] jpeg, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(jpeg);
        return CallAsync("setMyProfilePhoto", () =>
        {
            // InputProfilePhotoStatic: das Bild kommt als eigener Teil der Anfrage, „photo“ verweist mit attach:// darauf.
            var form = new MultipartFormDataContent
            {
                { new StringContent("""{"type":"static","photo":"attach://avatar"}"""), "photo" },
            };
            var file = new ByteArrayContent(jpeg);
            file.Headers.ContentType = new MediaTypeHeaderValue("image/jpeg");
            form.Add(file, "avatar", "mitschnitt.jpg");
            return new HttpRequestMessage(HttpMethod.Post, Uri("setMyProfilePhoto")) { Content = form };
        }, cancellationToken);
    }

    /// <summary>Liest <c>result</c> von <c>getUpdates</c>; Updates ohne Nachricht bekommen keinen Chat.</summary>
    public static IReadOnlyList<TelegramUpdate> ParseUpdates(JsonElement result)
    {
        if (result.ValueKind != JsonValueKind.Array)
        {
            throw new TelegramException("Telegram hat eine unlesbare Antwort geschickt.");
        }

        var updates = new List<TelegramUpdate>();
        foreach (var update in result.EnumerateArray())
        {
            if (!update.TryGetProperty("update_id", out var id) || !id.TryGetInt64(out var updateId))
            {
                continue;
            }

            TelegramChat? chat = null;
            if (update.TryGetProperty("message", out var message) && message.ValueKind == JsonValueKind.Object
                && message.TryGetProperty("chat", out var chatJson) && chatJson.ValueKind == JsonValueKind.Object
                && chatJson.TryGetProperty("id", out var chatId) && chatId.TryGetInt64(out var chatIdValue))
            {
                chat = new TelegramChat(chatIdValue, Text(chatJson, "type") ?? "", ChatName(chatJson));
            }

            updates.Add(new TelegramUpdate(updateId, chat));
        }

        return updates;
    }

    private static string ChatName(JsonElement chat)
    {
        var name = string.Join(' ', new[] { Text(chat, "first_name"), Text(chat, "last_name") }.OfType<string>());
        if (name.Length > 0)
        {
            return name;
        }

        return Text(chat, "title") ?? (Text(chat, "username") is { } user ? $"@{user}" : "Telegram-Chat");
    }

    private Uri Uri(string method)
    {
        var value = token();
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new TelegramException("Kein Bot-Token hinterlegt.");
        }

        if (value.Any(c => char.IsWhiteSpace(c) || c is '/' or '?' or '#'))
        {
            throw new TelegramException("Der Bot-Token hat ein ungültiges Format.");
        }

        // Als absoluter Text: relativ zu BaseAddress würde „bot123:ABC“ wegen des Doppelpunkts als Schema gelesen.
        return new Uri($"{BaseAddress.AbsoluteUri}bot{value}/{method}", UriKind.Absolute);
    }

    private HttpRequestMessage Post(string method, JsonObject body) =>
        new(HttpMethod.Post, Uri(method)) { Content = JsonContent.Create(body) };

    private async Task<JsonElement> CallAsync(string method, Func<HttpRequestMessage> build, CancellationToken cancellationToken)
    {
        for (var attempt = 1; ; attempt++)
        {
            using var request = build();
            JsonElement root;
            int status;
            try
            {
                using var response = await http.SendAsync(request, cancellationToken).ConfigureAwait(false);
                status = (int)response.StatusCode;
                var json = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
                using var document = JsonDocument.Parse(json);
                root = document.RootElement.Clone();
            }
            catch (HttpRequestException)
            {
                throw new TelegramException("Telegram ist nicht erreichbar.");
            }
            catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                throw new TelegramException("Telegram antwortet nicht.");
            }
            catch (JsonException)
            {
                throw new TelegramException($"Telegram hat eine unlesbare Antwort geschickt ({method}).");
            }
            catch (IOException)
            {
                throw new TelegramException("Die Audiodatei ließ sich nicht lesen.");
            }

            if (root.ValueKind == JsonValueKind.Object && root.TryGetProperty("ok", out var ok) && ok.ValueKind == JsonValueKind.True
                && root.TryGetProperty("result", out var result))
            {
                return result;
            }

            if (status == 429 && attempt == 1 && RetryAfter(root) is { } wait)
            {
                await _delay(wait, cancellationToken).ConfigureAwait(false);
                continue;
            }

            throw new TelegramException(Describe(status, method, root));
        }
    }

    private static TimeSpan? RetryAfter(JsonElement root)
    {
        if (root.ValueKind == JsonValueKind.Object && root.TryGetProperty("parameters", out var parameters)
            && parameters.ValueKind == JsonValueKind.Object && parameters.TryGetProperty("retry_after", out var seconds)
            && seconds.TryGetInt32(out var value) && value >= 0)
        {
            var wait = TimeSpan.FromSeconds(value);
            return wait <= _maxRetryAfter ? wait : null;
        }

        return null;
    }

    private static string Describe(int status, string method, JsonElement root)
    {
        if (root.ValueKind == JsonValueKind.Object && root.TryGetProperty("error_code", out var code) && code.TryGetInt32(out var value))
        {
            status = value;
        }

        var description = root.ValueKind == JsonValueKind.Object ? Text(root, "description") : null;
        if (description is { Length: > 200 })
        {
            description = description[..200];
        }

        return status switch
        {
            401 or 404 => "Telegram lehnt den Bot-Token ab.",
            403 => "Der Bot darf diesem Chat nicht schreiben – wurde er blockiert oder der Chat gelöscht?",
            409 when method == "getUpdates" => "Für den Bot ist ein Webhook eingerichtet oder ein anderes Programm liest seine Nachrichten.",
            413 => "Die Datei ist zu groß für Telegram.",
            429 => "Telegram bremst gerade – zu viele Nachrichten in kurzer Zeit.",
            _ => description is null ? $"Telegram hat abgelehnt (HTTP {status})." : $"Telegram hat abgelehnt (HTTP {status}: {description}).",
        };
    }

    private static string? Text(JsonElement element, string name) =>
        element.ValueKind == JsonValueKind.Object && element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
            && !string.IsNullOrWhiteSpace(value.GetString())
            ? value.GetString()!.Trim()
            : null;
}
