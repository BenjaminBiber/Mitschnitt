using Mitschnitt.Core.Abstractions;
using Mitschnitt.Core.Speech;
using Mitschnitt.Host.Abstractions;

namespace Mitschnitt.Platform.Windows;

/// <summary>Ersatzstimme über WinRT (<see cref="WindowsSpeechSynthesizer"/>).</summary>
public sealed class WindowsSystemVoice(IAudioEncoder encoder) : ISystemVoice
{
    /// <inheritdoc />
    public bool IsAvailable => WindowsSpeechSynthesizer.IsAvailable;

    /// <inheritdoc />
    public IReadOnlyList<SystemVoiceInfo> GermanVoices() =>
        [.. WindowsSpeechSynthesizer.GermanVoices().Select(v => new SystemVoiceInfo(v.Id, v.DisplayName, v.Language))];

    /// <inheritdoc />
    public ISpeechSynthesizer Create() => new WindowsSpeechSynthesizer(encoder);
}
