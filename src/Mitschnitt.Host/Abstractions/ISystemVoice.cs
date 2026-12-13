using Mitschnitt.Core.Speech;

namespace Mitschnitt.Host.Abstractions;

/// <summary>
/// Ersatzstimme des Systems (research.md › R9), heute nur unter Windows. Auf dem Mac gibt es keine
/// (<see cref="Speech.NoSystemVoice"/>).
/// </summary>
public interface ISystemVoice
{
    /// <summary>Mindestens eine deutsche Stimme ist installiert.</summary>
    bool IsAvailable { get; }

    /// <summary>Installierte deutsche Stimmen, die bevorzugte zuerst.</summary>
    IReadOnlyList<SystemVoiceInfo> GermanVoices();

    /// <summary>Sprachdienst mit dieser Stimme.</summary>
    /// <exception cref="InvalidOperationException">Keine Ersatzstimme verfügbar.</exception>
    ISpeechSynthesizer Create();
}
