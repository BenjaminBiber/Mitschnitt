using Mitschnitt.Core.Speech;
using Mitschnitt.Host.Abstractions;

namespace Mitschnitt.Host.Speech;

/// <summary>Keine Ersatzstimme (macOS, Entscheidung F2): Ohne ElevenLabs entsteht eine Folge ohne Audio.</summary>
public sealed class NoSystemVoice : ISystemVoice
{
    /// <inheritdoc />
    public bool IsAvailable => false;

    /// <inheritdoc />
    public IReadOnlyList<SystemVoiceInfo> GermanVoices() => [];

    /// <inheritdoc />
    public ISpeechSynthesizer Create() => throw new InvalidOperationException("Auf diesem System gibt es keine Ersatzstimme.");
}
