namespace Mitschnitt.Core.Claude;

/// <summary>Ordnet stdout/stderr eines beendeten <c>claude</c>-Prozesses einer Klasse zu (contracts/claude-aufruf.md › Klassifikation).</summary>
public static class ClaudeOutcomeClassifier
{
    private static readonly string[] _authPrefixes = ["Failed to authenticate", "Not logged in", "Invalid API key"];

    /// <summary>Klassifiziert einen beendeten Prozess; Zeitgrenze und Startfehler behandelt der Runner.</summary>
    public static ClaudeOutcome Classify(string stdout, string stderr, int exitCode, string jsonSchema)
    {
        var parsed = ClaudeResultParser.TryParse(stdout);
        if (parsed is null)
        {
            var text = FirstNonEmpty(stderr, stdout);
            return new ClaudeOutcome
            {
                Kind = IsAuth(text) ? ClaudeOutcomeKind.Auth
                    : UsageLimitDetector.IsUsageLimit(null, text) ? ClaudeOutcomeKind.UsageLimit
                    : ClaudeOutcomeKind.Error,
                Message = text ?? $"claude endete mit Exit-Code {exitCode} ohne Ausgabe.",
            };
        }

        var outcome = new ClaudeOutcome { Kind = ClaudeOutcomeKind.Ok, RawResult = parsed.Result, Usage = parsed.Usage };
        if (parsed.IsError)
        {
            var message = parsed.Result ?? FirstNonEmpty(stderr) ?? $"claude meldete einen Fehler ({parsed.TerminalReason}).";
            var kind = IsAuth(parsed.Result) ? ClaudeOutcomeKind.Auth
                : UsageLimitDetector.IsUsageLimit(parsed.ApiErrorStatus, parsed.Result) ? ClaudeOutcomeKind.UsageLimit
                : ClaudeOutcomeKind.Error;
            return outcome with { Kind = kind, Message = message };
        }

        if (parsed.StructuredJson is null)
        {
            return outcome with { Kind = ClaudeOutcomeKind.SchemaError, Message = "Kein strukturiertes Ergebnis in der Antwort." };
        }

        var errors = SchemaValidator.Validate(parsed.StructuredJson, jsonSchema);
        return errors.Count > 0
            ? outcome with { Kind = ClaudeOutcomeKind.SchemaError, StructuredJson = parsed.StructuredJson, Message = string.Join("; ", errors) }
            : outcome with { StructuredJson = parsed.StructuredJson };
    }

    /// <summary><c>true</c>, wenn der Text mit einer Anmeldefehler-Meldung beginnt.</summary>
    public static bool IsAuth(string? text)
    {
        var trimmed = text?.TrimStart();
        return trimmed is not null && _authPrefixes.Any(p => trimmed.StartsWith(p, StringComparison.OrdinalIgnoreCase));
    }

    private static string? FirstNonEmpty(params string?[] texts) =>
        texts.Select(t => t?.Trim()).FirstOrDefault(t => !string.IsNullOrEmpty(t));
}
