using Mitschnitt.Core.Abstractions;
using Mitschnitt.Core.Settings;
using Mitschnitt.Core.Speech;
using Mitschnitt.Core.Storage.Repositories;
using Mitschnitt.Core.Usage;
using Mitschnitt.Host.Abstractions;

namespace Mitschnitt.Host.Speech;

/// <summary>
/// Baut den Sprachdienst zu den Stimmen-Einstellungen: ElevenLabs mit Schlüssel aus dem <see cref="ISecretStore"/> und
/// Buchung im gemeinsamen <see cref="UsageLedger"/> (aktuelles Monatslimit, Warnung bei 80 %), sonst die Ersatzstimme
/// des Systems (<see cref="ISystemVoice"/>, heute nur Windows).
/// </summary>
public sealed class SpeechSynthesizerFactory(ISecretStore secrets, UsageLedger usage, ISystemVoice systemVoice) : ISpeechVoices
{
    private static readonly HttpClient _http = new() { Timeout = TimeSpan.FromSeconds(60) };

    /// <inheritdoc />
    public bool ElevenLabsConfigured => secrets.Has(SecretsEditor.ElevenLabsService);

    /// <inheritdoc />
    public bool WindowsAvailable => systemVoice.IsAvailable;

    /// <inheritdoc />
    public ISpeechSynthesizer Create(AudioVoice voice, SpeechSettings speech, PronunciationLexicon lexicon) =>
        Create(speech with { Provider = voice == AudioVoice.Windows ? SpeechProvider.Windows : SpeechProvider.Elevenlabs }, lexicon);

    /// <summary>Sprachdienst für <paramref name="speech"/> mit der Aussprache-Liste <paramref name="lexicon"/>.</summary>
    public ISpeechSynthesizer Create(SpeechSettings speech, PronunciationLexicon lexicon)
    {
        if (speech.Provider == SpeechProvider.Windows)
        {
            return systemVoice.Create();
        }

        return new ElevenLabsDialogSynthesizer(_http, () => secrets.Get(SecretsEditor.ElevenLabsService), speech, lexicon, usage);
    }
}
