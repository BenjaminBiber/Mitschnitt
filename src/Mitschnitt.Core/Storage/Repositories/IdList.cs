using System.Text.Json;

namespace Mitschnitt.Core.Storage.Repositories;

/// <summary>Spaltenformat für Listen von IDs: ein JSON-Array wie <c>[1,4]</c>.</summary>
public static class IdList
{
    /// <summary>Liest die Liste; Unlesbares und alles, was keine ganze Zahl ist, fällt weg.</summary>
    public static IReadOnlyList<long> Parse(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return [];
        }

        try
        {
            using var document = JsonDocument.Parse(json);
            return document.RootElement.ValueKind == JsonValueKind.Array
                ? [.. document.RootElement.EnumerateArray()
                    .Where(e => e.ValueKind == JsonValueKind.Number && e.TryGetInt64(out _)).Select(e => e.GetInt64())]
                : [];
        }
        catch (JsonException)
        {
            return [];
        }
    }

    /// <summary>Schreibt die Liste ohne Dubletten, aufsteigend.</summary>
    public static string Format(IEnumerable<long> ids) => JsonSerializer.Serialize(ids.Distinct().Order());
}
