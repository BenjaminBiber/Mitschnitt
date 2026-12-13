using System.Globalization;
using System.Text.Json;
using Mitschnitt.Core.Bridge;
using Mitschnitt.Core.Episodes;
using Mitschnitt.Core.Settings;
using Mitschnitt.Core.Storage.Repositories;

namespace Mitschnitt.Core.Speech;

/// <summary>
/// Bridge-Anfrage <c>speech.preview</c> <c>{text, speech?}</c>: spricht den Text nacheinander mit Stimme A und B als MP3 unter
/// <c>media/preview/</c>. <c>speech</c> (Format wie in <c>settings.json</c>) erlaubt eine Probe noch ungespeicherter Stimmen;
/// die Aussprache-Liste gilt wie in der Folge. Es bleibt nur die jüngste Probe liegen.
/// </summary>
public sealed class SpeechPreview(
    SettingsStore settings,
    PronunciationRepository pronunciations,
    Func<SpeechSettings, PronunciationLexicon, ISpeechSynthesizer> synthesizerFor,
    string mediaFolder,
    TimeProvider time)
{
    /// <summary>Höchstlänge des Probetextes.</summary>
    public const int MaxTextLength = 200;

    /// <summary>Unterordner der Proben im Medienordner.</summary>
    public const string Folder = "preview";

    private readonly SemaphoreSlim _gate = new(1, 1);

    /// <summary>Erzeugt die Hörprobe.</summary>
    /// <exception cref="BridgeException"><c>VALIDATION</c> bei fehlendem Text oder ungültigen Stimmen, <c>CONFLICT</c> während einer
    /// anderen Probe, <c>UNAVAILABLE</c>, wenn der Sprachdienst nicht eingerichtet ist, das Limit nicht reicht oder ablehnt.</exception>
    public async Task<SpeechPreviewResult> CreateAsync(JsonElement? payload, CancellationToken cancellationToken)
    {
        var text = BridgePayload.RequireString(payload, "text", MaxTextLength);
        var speech = ReadSpeech(payload) ?? settings.Load().Speech;
        if (!await _gate.WaitAsync(0, cancellationToken).ConfigureAwait(false))
        {
            throw new BridgeException(BridgeErrorCodes.Conflict, "Es wird gerade schon eine Probe erzeugt.");
        }

        try
        {
            var lexicon = new PronunciationLexicon(pronunciations.ListEnabled());
            var synthesizer = synthesizerFor(speech, lexicon);
            var result = await SynthesizeAsync(synthesizer, text, cancellationToken).ConfigureAwait(false);
            if (result.Mp3.Length == 0)
            {
                throw new BridgeException(BridgeErrorCodes.Unavailable, "Die Probe enthält keinen sprechbaren Text.");
            }

            var name = "probe-" + time.GetUtcNow().ToString("yyyyMMdd-HHmmssfff", CultureInfo.InvariantCulture) + ".mp3";
            var folder = Path.Combine(mediaFolder, Folder);
            Directory.CreateDirectory(folder);
            DeleteOlderProbes(folder);
            await File.WriteAllBytesAsync(Path.Combine(folder, name), result.Mp3, cancellationToken).ConfigureAwait(false);
            var provider = speech.Provider == SpeechProvider.Windows ? "windows" : "elevenlabs";
            return new SpeechPreviewResult(MediaUrl.For($"{Folder}/{name}")!, provider, result.Credits);
        }
        finally
        {
            _gate.Release();
        }
    }

    private static async Task<SpeechChunkResult> SynthesizeAsync(ISpeechSynthesizer synthesizer, string text, CancellationToken cancellationToken)
    {
        try
        {
            return await synthesizer.SynthesizeAsync([new(DialogueSpeaker.A, text), new(DialogueSpeaker.B, text)], null, cancellationToken)
                .ConfigureAwait(false);
        }
        catch (SpeechQuotaExceededException)
        {
            throw new BridgeException(BridgeErrorCodes.Unavailable, "Das ElevenLabs-Monatslimit reicht für die Probe nicht mehr.");
        }
        catch (InvalidOperationException ex)
        {
            // Meldungen der Sprachdienste wie „ElevenLabs ist nicht eingerichtet.“ – ohne Schlüssel oder Inhalte.
            throw new BridgeException(BridgeErrorCodes.Unavailable, ex.Message);
        }
        catch (HttpRequestException ex)
        {
            var status = ex.StatusCode is { } code ? $" (HTTP {(int)code})" : string.Empty;
            throw new BridgeException(BridgeErrorCodes.Unavailable, $"Der Sprachdienst hat die Probe abgelehnt{status}.");
        }
        catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            throw new BridgeException(BridgeErrorCodes.Unavailable, "Der Sprachdienst antwortet nicht.");
        }
    }

    private static SpeechSettings? ReadSpeech(JsonElement? payload)
    {
        if (BridgePayload.OptionalObject(payload, "speech") is not { } json)
        {
            return null;
        }

        SpeechSettings speech;
        try
        {
            speech = SettingsStore.FromJson<SpeechSettings>(json);
        }
        catch (JsonException)
        {
            throw new BridgeException(BridgeErrorCodes.Validation, "Die Stimmen-Einstellungen sind ungültig.");
        }

        if (speech.Provider == SpeechProvider.Elevenlabs && (string.IsNullOrWhiteSpace(speech.VoiceA) || string.IsNullOrWhiteSpace(speech.VoiceB)))
        {
            throw new BridgeException(BridgeErrorCodes.Validation, "Für ElevenLabs müssen beide Stimmen angegeben sein.");
        }

        return speech with { VoiceA = speech.VoiceA.Trim(), VoiceB = speech.VoiceB.Trim() };
    }

    private static void DeleteOlderProbes(string folder)
    {
        foreach (var file in Directory.EnumerateFiles(folder, "probe-*.mp3"))
        {
            try
            {
                File.Delete(file);
            }
            catch (IOException)
            {
                // Spielt die Oberfläche die alte Probe noch ab, bleibt sie bis zur nächsten liegen.
            }
            catch (UnauthorizedAccessException)
            {
            }
        }
    }
}
