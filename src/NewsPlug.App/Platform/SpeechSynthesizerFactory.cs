using System.Net.Http;
using NewsPlug.Core.Abstractions;
using NewsPlug.Core.Settings;
using NewsPlug.Core.Speech;
using NewsPlug.Core.Storage.Repositories;
using NewsPlug.Core.Usage;

namespace NewsPlug.App.Platform;

/// <summary>
/// Baut den Sprachdienst zu den Stimmen-Einstellungen: ElevenLabs mit Schlüssel aus dem <see cref="ISecretStore"/> und
/// Buchung gegen das aktuelle Monatslimit, sonst die Windows-Stimme.
/// </summary>
public sealed class SpeechSynthesizerFactory(
    ISecretStore secrets,
    SettingsStore settings,
    UsageLedgerRepository ledger,
    ClaudeCallRepository claudeCalls,
    IAudioEncoder encoder,
    TimeProvider time) : ISpeechVoices
{
    private static readonly HttpClient _http = new() { Timeout = TimeSpan.FromSeconds(60) };

    /// <inheritdoc />
    public bool ElevenLabsConfigured => secrets.Has(SecretsEditor.ElevenLabsService);

    /// <inheritdoc />
    public bool WindowsAvailable => WindowsSpeechSynthesizer.IsAvailable;

    /// <inheritdoc />
    public ISpeechSynthesizer Create(AudioVoice voice, SpeechSettings speech, PronunciationLexicon lexicon) =>
        Create(speech with { Provider = voice == AudioVoice.Windows ? SpeechProvider.Windows : SpeechProvider.Elevenlabs }, lexicon);

    /// <summary>Sprachdienst für <paramref name="speech"/> mit der Aussprache-Liste <paramref name="lexicon"/>.</summary>
    public ISpeechSynthesizer Create(SpeechSettings speech, PronunciationLexicon lexicon)
    {
        if (speech.Provider == SpeechProvider.Windows)
        {
            return new WindowsSpeechSynthesizer(encoder);
        }

        var usage = new UsageLedger(ledger, claudeCalls, new LimitPolicy(settings.Load().Limits), time);
        return new ElevenLabsDialogSynthesizer(_http, () => secrets.Get(SecretsEditor.ElevenLabsService), speech, lexicon, usage);
    }
}
