using System.Text.Json;
using System.Text.Json.Serialization;

namespace Mitschnitt.Core.Sources;

/// <summary>Cursor <c>{"since":…,"seen":[…]}</c> für Feeds, YouTube-Kanäle und beobachtete Seiten.</summary>
public sealed record SeenCursor
{
    /// <summary>Höchstzahl gemerkter Kennungen bei Feeds.</summary>
    public const int MaxSeen = 200;

    /// <summary>Jüngste bekannte Veröffentlichung.</summary>
    [JsonPropertyName("since")]
    public DateTimeOffset? Since { get; init; }

    /// <summary>Bereits gesehene Kennungen, neueste zuerst.</summary>
    [JsonPropertyName("seen")]
    public IReadOnlyList<string> Seen { get; init; } = [];

    /// <summary>Liest den Cursor; null bei leerem oder unlesbarem Text.</summary>
    public static SeenCursor? Parse(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return null;
        }

        try
        {
            return JsonSerializer.Deserialize<SeenCursor>(json);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>Schreibt den Cursor als JSON.</summary>
    public string ToJson() => JsonSerializer.Serialize(this);
}
