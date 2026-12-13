using System.Text.Json.Serialization;

namespace Mitschnitt.Core.Settings;

/// <summary>Anbieter der Sprachausgabe; in JSON klein geschrieben.</summary>
public enum SpeechProvider
{
    /// <summary>ElevenLabs.</summary>
    [JsonStringEnumMemberName("elevenlabs")]
    Elevenlabs,

    /// <summary>Windows-Stimmen.</summary>
    [JsonStringEnumMemberName("windows")]
    Windows,
}
