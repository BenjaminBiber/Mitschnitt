namespace Mitschnitt.Core.Settings;

/// <summary>Sprachausgabe.</summary>
public sealed record SpeechSettings
{
    /// <summary>Anbieter der Stimmen.</summary>
    public SpeechProvider Provider { get; init; } = SpeechProvider.Elevenlabs;

    /// <summary>ElevenLabs-Stimme A.</summary>
    public string VoiceA { get; init; } = "6IEvIqBOPOMUc5HwR9sQ";

    /// <summary>ElevenLabs-Stimme B.</summary>
    public string VoiceB { get; init; } = "DEZHhPbmb8LVZmWufkCh";

    /// <summary>Sprechstil.</summary>
    public SpeechStyle Style { get; init; } = SpeechStyle.Lively;

    /// <summary>Windows-Stimme A.</summary>
    public string? WindowsVoiceA { get; init; }

    /// <summary>Windows-Stimme B.</summary>
    public string? WindowsVoiceB { get; init; }
}
