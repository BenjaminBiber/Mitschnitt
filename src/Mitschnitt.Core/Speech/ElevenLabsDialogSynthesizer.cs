using System.Globalization;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json.Serialization;
using Mitschnitt.Core.Settings;
using Mitschnitt.Core.Storage.Repositories;
using Mitschnitt.Core.Usage;

namespace Mitschnitt.Core.Speech;

/// <summary>
/// Vertont Abschnitte über ElevenLabs <c>POST /v1/text-to-dialogue</c> (<c>eleven_v3</c>, <c>mp3_44100_128</c>), Research R8.
/// Vor dem Aufruf werden die gesendeten Zeichen im Verbrauchsbuch vorgemerkt, danach wird der Antwort-Kopf
/// <c>character-cost</c> gebucht; scheitert der Aufruf, wird die Vormerkung freigegeben.
/// </summary>
public sealed class ElevenLabsDialogSynthesizer(
    HttpClient http, Func<string?> apiKey, SpeechSettings settings, PronunciationLexicon lexicon, UsageLedger ledger) : ISpeechSynthesizer
{
    /// <summary>Endpunkt inkl. Ausgabeformat.</summary>
    public static readonly Uri Endpoint = new("https://api.elevenlabs.io/v1/text-to-dialogue?output_format=mp3_44100_128");

    /// <summary>Modell.</summary>
    public const string ModelId = "eleven_v3";

    /// <summary>Name des Schlüssels im <see cref="Abstractions.ISecretStore"/>.</summary>
    public const string SecretService = "elevenlabs";

    /// <summary>Stability je Sprechweise; null = Standard des Dienstes.</summary>
    public static double? Stability(SpeechStyle style) => style switch
    {
        SpeechStyle.Lively => 0.0,
        SpeechStyle.Natural => 0.5,
        _ => null,
    };

    /// <inheritdoc />
    public async Task<SpeechChunkResult> SynthesizeAsync(IReadOnlyList<DialogueTurn> chunk, long? runId = null, CancellationToken cancellationToken = default)
    {
        var key = apiKey();
        if (string.IsNullOrWhiteSpace(key))
            throw new InvalidOperationException("ElevenLabs ist nicht eingerichtet.");

        var inputs = chunk
            .Select(t => new DialogueInput(lexicon.Apply(t.Text), t.Speaker == DialogueSpeaker.A ? settings.VoiceA : settings.VoiceB))
            .ToList();
        var chars = inputs.Sum(i => i.Text.Length);
        var reservation = ledger.Reserve(UsageService.Elevenlabs, chars, runId, "text-to-dialogue")
            ?? throw new SpeechQuotaExceededException($"ElevenLabs-Monatslimit reicht nicht für {chars} Zeichen.");

        try
        {
            var stability = Stability(settings.Style);
            var body = new DialogueRequest(inputs, ModelId, stability is null ? null : new DialogueSettings(stability.Value));
            using var request = new HttpRequestMessage(HttpMethod.Post, Endpoint) { Content = JsonContent.Create(body) };
            request.Headers.Add("xi-api-key", key);
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("audio/mpeg"));

            using var response = await http.SendAsync(request, cancellationToken).ConfigureAwait(false);
            response.EnsureSuccessStatusCode();
            var mp3 = await response.Content.ReadAsByteArrayAsync(cancellationToken).ConfigureAwait(false);
            var credits = CharacterCost(response) ?? chars;
            ledger.Book(reservation, credits, "text-to-dialogue");
            return new SpeechChunkResult(mp3, credits);
        }
        catch
        {
            ledger.Release(reservation, "text-to-dialogue fehlgeschlagen");
            throw;
        }
    }

    private static double? CharacterCost(HttpResponseMessage response) =>
        response.Headers.TryGetValues("character-cost", out var values)
        && double.TryParse(values.FirstOrDefault(), NumberStyles.Float, CultureInfo.InvariantCulture, out var cost)
            ? cost
            : null;

    private sealed record DialogueRequest(
        [property: JsonPropertyName("inputs")] IReadOnlyList<DialogueInput> Inputs,
        [property: JsonPropertyName("model_id")] string ModelId,
        [property: JsonPropertyName("settings"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] DialogueSettings? Settings);

    private sealed record DialogueInput(
        [property: JsonPropertyName("text")] string Text,
        [property: JsonPropertyName("voice_id")] string VoiceId);

    private sealed record DialogueSettings([property: JsonPropertyName("stability")] double Stability);
}
