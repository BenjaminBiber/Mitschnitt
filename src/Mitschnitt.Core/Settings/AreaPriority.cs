using System.Text.Json.Serialization;

namespace Mitschnitt.Core.Settings;

/// <summary>Wichtigkeit eines Themenbereichs (<c>settings.json</c> › <c>areaPriorities</c>); in JSON klein geschrieben.</summary>
public enum AreaPriority
{
    /// <summary>Weniger wichtig: kein fester Platz, Rangfolge mal 0,7.</summary>
    [JsonStringEnumMemberName("low")]
    Low,

    /// <summary>Normal: ein fester Platz, Rangfolge unverändert.</summary>
    [JsonStringEnumMemberName("normal")]
    Normal,

    /// <summary>Wichtig: zwei feste Plätze, Rangfolge mal 1,4, im Hörerprofil als Schwerpunkt.</summary>
    [JsonStringEnumMemberName("high")]
    High,
}
