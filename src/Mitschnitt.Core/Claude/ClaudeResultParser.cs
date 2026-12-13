using System.Text.Json;

namespace Mitschnitt.Core.Claude;

/// <summary>Liest die JSON-Antwort von <c>claude --output-format json</c> (research.md › R2).</summary>
public static class ClaudeResultParser
{
    /// <summary>Liest stdout; <c>null</c>, wenn kein Ergebnisobjekt darin steht.</summary>
    public static ClaudeResult? TryParse(string? stdout)
    {
        if (string.IsNullOrWhiteSpace(stdout))
        {
            return null;
        }

        // Normalfall: ein Objekt. Sonst die letzte Zeile, die wie ein Objekt aussieht (vorangestellte Hinweise).
        var candidates = new List<string> { stdout.Trim() };
        candidates.AddRange(stdout.Split('\n').Select(l => l.Trim()).Where(l => l.StartsWith('{')).Reverse());
        foreach (var candidate in candidates)
        {
            if (TryParseObject(candidate) is { } result)
            {
                return result;
            }
        }

        return null;
    }

    private static ClaudeResult? TryParseObject(string text)
    {
        try
        {
            using var document = JsonDocument.Parse(text);
            var root = document.RootElement;
            return root.ValueKind == JsonValueKind.Object ? Read(root) : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static ClaudeResult Read(JsonElement root)
    {
        var result = String(root, "result");
        return new ClaudeResult
        {
            IsError = root.TryGetProperty("is_error", out var isError) && isError.ValueKind == JsonValueKind.True,
            Result = result,
            StructuredJson = Structured(root, result),
            ApiErrorStatus = Number(root, "api_error_status") is { } status ? (int)status : null,
            TerminalReason = String(root, "terminal_reason"),
            PermissionDenials = Denials(root),
            Usage = Usage(root),
        };
    }

    private static string? Structured(JsonElement root, string? result)
    {
        if (root.TryGetProperty("structured_output", out var structured)
            && structured.ValueKind is JsonValueKind.Object or JsonValueKind.Array)
        {
            return structured.GetRawText();
        }

        return ParseResultAsJson(result);
    }

    /// <summary>Rückfall: <c>result</c> als JSON, auch in einem Markdown-Codeblock.</summary>
    private static string? ParseResultAsJson(string? result)
    {
        if (string.IsNullOrWhiteSpace(result))
        {
            return null;
        }

        var text = result.Trim();
        if (text.StartsWith("```", StringComparison.Ordinal))
        {
            var firstLineEnd = text.IndexOf('\n');
            var fenceEnd = text.LastIndexOf("```", StringComparison.Ordinal);
            if (firstLineEnd < 0 || fenceEnd <= firstLineEnd)
            {
                return null;
            }

            text = text[(firstLineEnd + 1)..fenceEnd].Trim();
        }

        try
        {
            using var document = JsonDocument.Parse(text);
            return document.RootElement.ValueKind is JsonValueKind.Object or JsonValueKind.Array
                ? document.RootElement.GetRawText()
                : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static ClaudeUsage Usage(JsonElement root)
    {
        var usage = root.TryGetProperty("usage", out var u) && u.ValueKind == JsonValueKind.Object ? u : default;
        var serverTools = usage.ValueKind == JsonValueKind.Object
            && usage.TryGetProperty("server_tool_use", out var s) && s.ValueKind == JsonValueKind.Object ? s : default;

        // Websuchen stehen verlässlich nur in modelUsage.<modell>.webSearchRequests (R2).
        var modelSearches = 0L;
        if (root.TryGetProperty("modelUsage", out var models) && models.ValueKind == JsonValueKind.Object)
        {
            foreach (var model in models.EnumerateObject())
            {
                modelSearches += Number(model.Value, "webSearchRequests") ?? 0;
            }
        }

        return new ClaudeUsage
        {
            InputTokens = Number(usage, "input_tokens") ?? 0,
            OutputTokens = Number(usage, "output_tokens") ?? 0,
            CacheRead = Number(usage, "cache_read_input_tokens") ?? 0,
            CacheCreation = Number(usage, "cache_creation_input_tokens") ?? 0,
            WebSearches = (int)Math.Max(modelSearches, Number(serverTools, "web_search_requests") ?? 0),
            WebFetches = (int)(Number(serverTools, "web_fetch_requests") ?? 0),
            ReportedCostUsd = root.TryGetProperty("total_cost_usd", out var cost) && cost.ValueKind == JsonValueKind.Number
                ? cost.GetDouble()
                : null,
            DurationMs = Number(root, "duration_ms") ?? 0,
            NumTurns = (int)(Number(root, "num_turns") ?? 0),
        };
    }

    private static IReadOnlyList<string> Denials(JsonElement root)
    {
        if (!root.TryGetProperty("permission_denials", out var denials) || denials.ValueKind != JsonValueKind.Array)
        {
            return [];
        }

        return denials.EnumerateArray()
            .Select(d => d.ValueKind == JsonValueKind.Object ? String(d, "tool_name") : null)
            .OfType<string>()
            .ToList();
    }

    private static string? String(JsonElement element, string name) =>
        element.ValueKind == JsonValueKind.Object && element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;

    private static long? Number(JsonElement element, string name) =>
        element.ValueKind == JsonValueKind.Object && element.TryGetProperty(name, out var value)
            && value.ValueKind == JsonValueKind.Number && value.TryGetInt64(out var number)
            ? number
            : null;
}
