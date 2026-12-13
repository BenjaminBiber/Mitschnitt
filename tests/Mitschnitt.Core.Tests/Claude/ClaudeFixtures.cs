using System.Text.Json;

namespace Mitschnitt.Core.Tests.Claude;

/// <summary>Rohe Antworten aus dem Vorversuch (research.md › R2) und gebaute Antworten für weitere Fälle.</summary>
internal static class ClaudeFixtures
{
    public const string StadtSchema =
        """{"type":"object","required":["stadt"],"properties":{"stadt":{"type":"string"}},"additionalProperties":false}""";

    public static string Load(string name) => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Claude", "Fixtures", name));

    /// <summary>Antwort im Format von <c>--output-format json</c>.</summary>
    public static string Response(bool isError, string? result, int? apiErrorStatus = null, string? structuredJson = null)
    {
        var fields = new Dictionary<string, object?>
        {
            ["type"] = "result",
            ["is_error"] = isError,
            ["result"] = result,
            ["api_error_status"] = apiErrorStatus,
            ["terminal_reason"] = isError ? "api_error" : "completed",
            ["duration_ms"] = 120,
            ["num_turns"] = 1,
            ["total_cost_usd"] = 0.001,
            ["usage"] = new Dictionary<string, object> { ["input_tokens"] = 3, ["output_tokens"] = 4 },
        };
        if (structuredJson is not null)
        {
            fields["structured_output"] = JsonDocument.Parse(structuredJson).RootElement;
        }

        return JsonSerializer.Serialize(fields);
    }
}
