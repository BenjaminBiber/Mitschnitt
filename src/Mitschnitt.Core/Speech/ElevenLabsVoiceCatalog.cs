using System.Text.Json;
using Mitschnitt.Core.Bridge;

namespace Mitschnitt.Core.Speech;

/// <summary>
/// Liest über ElevenLabs <c>GET /v1/voices</c> die Stimmen, die im Konto des Nutzers liegen (eigene, geklonte, aus der
/// Bibliothek übernommene und die Standardstimmen). Der Aufruf kostet keine Credits.
/// </summary>
public sealed class ElevenLabsVoiceCatalog(HttpClient http, Func<string?> apiKey)
{
    /// <summary>Endpunkt.</summary>
    public static readonly Uri Endpoint = new("https://api.elevenlabs.io/v1/voices");

    private static readonly string[] LabelOrder = ["gender", "age", "accent", "language", "descriptive", "description", "use_case"];

    /// <summary>Stimmen nach Name.</summary>
    /// <exception cref="BridgeException"><c>UNAVAILABLE</c>, wenn kein Schlüssel hinterlegt ist oder der Dienst nicht antwortet oder ablehnt.</exception>
    public async Task<IReadOnlyList<ElevenLabsVoice>> ListAsync(CancellationToken cancellationToken)
    {
        var key = apiKey();
        if (string.IsNullOrWhiteSpace(key))
        {
            throw new BridgeException(BridgeErrorCodes.Unavailable, "ElevenLabs ist nicht eingerichtet – Schlüssel im Reiter Zugänge hinterlegen.");
        }

        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, Endpoint);
            request.Headers.Add("xi-api-key", key);
            using var response = await http.SendAsync(request, cancellationToken).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
            {
                var hint = (int)response.StatusCode == 401 ? " Der Schlüssel ist ungültig oder darf keine Stimmen lesen." : string.Empty;
                throw new BridgeException(BridgeErrorCodes.Unavailable, $"ElevenLabs hat die Stimmenliste abgelehnt (HTTP {(int)response.StatusCode}).{hint}");
            }

            var json = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
            return Parse(json);
        }
        catch (HttpRequestException)
        {
            throw new BridgeException(BridgeErrorCodes.Unavailable, "ElevenLabs ist nicht erreichbar.");
        }
        catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            throw new BridgeException(BridgeErrorCodes.Unavailable, "ElevenLabs antwortet nicht.");
        }
        catch (JsonException)
        {
            throw new BridgeException(BridgeErrorCodes.Unavailable, "Die Stimmenliste von ElevenLabs ist unlesbar.");
        }
    }

    /// <summary>Liest die Antwort <c>{"voices":[{voice_id, name, category, labels}]}</c>; Einträge ohne ID oder Name fallen weg.</summary>
    public static IReadOnlyList<ElevenLabsVoice> Parse(string json)
    {
        using var document = JsonDocument.Parse(json);
        if (document.RootElement.ValueKind != JsonValueKind.Object
            || !document.RootElement.TryGetProperty("voices", out var voices) || voices.ValueKind != JsonValueKind.Array)
        {
            throw new JsonException("voices fehlt");
        }

        var result = new List<ElevenLabsVoice>();
        foreach (var voice in voices.EnumerateArray())
        {
            var id = Text(voice, "voice_id");
            var name = Text(voice, "name");
            if (id is null || name is null)
            {
                continue;
            }

            result.Add(new ElevenLabsVoice(id, name, Details(voice), Text(voice, "category")));
        }

        return [.. result.OrderBy(v => v.Name, StringComparer.CurrentCultureIgnoreCase)];
    }

    private static string? Details(JsonElement voice)
    {
        if (!voice.TryGetProperty("labels", out var labels) || labels.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        var parts = LabelOrder.Select(label => Text(labels, label)).OfType<string>().Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        return parts.Count == 0 ? null : string.Join(" · ", parts);
    }

    private static string? Text(JsonElement element, string name) =>
        element.ValueKind == JsonValueKind.Object && element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
            && !string.IsNullOrWhiteSpace(value.GetString())
            ? value.GetString()!.Trim()
            : null;
}
