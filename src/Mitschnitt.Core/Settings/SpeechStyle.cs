using System.Text.Json.Serialization;

namespace Mitschnitt.Core.Settings;

/// <summary>Sprechstil; in JSON klein geschrieben.</summary>
public enum SpeechStyle
{
    /// <summary>Lebhaft.</summary>
    [JsonStringEnumMemberName("lively")]
    Lively,

    /// <summary>Natürlich.</summary>
    [JsonStringEnumMemberName("natural")]
    Natural,

    /// <summary>Neutral.</summary>
    [JsonStringEnumMemberName("neutral")]
    Neutral,
}
