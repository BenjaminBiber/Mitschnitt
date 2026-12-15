using System.Text.Json.Serialization;

namespace Mitschnitt.Core.Settings;

/// <summary>Frühere Wichtigkeit eines Themenbereichs (<c>settings.json</c> › <c>areaPriorities</c>), nur noch für die Übernahme in die Kanäle.</summary>
public enum AreaPriority
{
    /// <summary>Weniger wichtig.</summary>
    [JsonStringEnumMemberName("low")]
    Low,

    /// <summary>Normal.</summary>
    [JsonStringEnumMemberName("normal")]
    Normal,

    /// <summary>Wichtig.</summary>
    [JsonStringEnumMemberName("high")]
    High,
}
