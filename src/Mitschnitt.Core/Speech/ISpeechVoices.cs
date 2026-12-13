using Mitschnitt.Core.Settings;
using Mitschnitt.Core.Storage.Repositories;

namespace Mitschnitt.Core.Speech;

/// <summary>Verfügbare Sprachdienste für die Vertonung einer Folge (research.md › R9): ElevenLabs und die Windows-Ersatzstimme.</summary>
public interface ISpeechVoices
{
    /// <summary>Für ElevenLabs ist ein Schlüssel hinterlegt.</summary>
    bool ElevenLabsConfigured { get; }

    /// <summary>Mindestens eine deutsche Windows-Stimme ist installiert.</summary>
    bool WindowsAvailable { get; }

    /// <summary>Sprachdienst für <paramref name="voice"/> mit den Stimmen aus <paramref name="speech"/> und der Aussprache-Liste.</summary>
    ISpeechSynthesizer Create(AudioVoice voice, SpeechSettings speech, PronunciationLexicon lexicon);
}
