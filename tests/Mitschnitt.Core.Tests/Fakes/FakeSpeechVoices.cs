using Mitschnitt.Core.Settings;
using Mitschnitt.Core.Speech;
using Mitschnitt.Core.Storage.Repositories;

namespace Mitschnitt.Core.Tests.Fakes;

/// <summary>Sprachdienste für Tests: ElevenLabs und Windows als <see cref="FakeSynthesizer"/>, Verfügbarkeit einstellbar.</summary>
public sealed class FakeSpeechVoices : ISpeechVoices
{
    public bool ElevenLabsConfigured { get; set; } = true;

    public bool WindowsAvailable { get; set; } = true;

    public FakeSynthesizer ElevenLabs { get; } = new(0x11, credits: 10);

    public FakeSynthesizer Windows { get; } = new(0x22, credits: 0);

    public ISpeechSynthesizer Create(AudioVoice voice, SpeechSettings speech, PronunciationLexicon lexicon) =>
        voice == AudioVoice.Elevenlabs ? ElevenLabs : Windows;
}
