namespace Mitschnitt.Core.Claude;

/// <summary>Gelesene Felder der JSON-Antwort von <c>claude --output-format json</c> (contracts/claude-aufruf.md › Ergebnis).</summary>
public sealed record ClaudeResult
{
    /// <summary><c>is_error</c>.</summary>
    public bool IsError { get; init; }

    /// <summary><c>result</c>.</summary>
    public string? Result { get; init; }

    /// <summary><c>structured_output</c> als JSON-Text, sonst <c>result</c>, wenn es JSON ist; sonst <c>null</c>.</summary>
    public string? StructuredJson { get; init; }

    /// <summary><c>api_error_status</c>.</summary>
    public int? ApiErrorStatus { get; init; }

    /// <summary><c>terminal_reason</c>.</summary>
    public string? TerminalReason { get; init; }

    /// <summary>Werkzeugnamen aus <c>permission_denials</c>.</summary>
    public IReadOnlyList<string> PermissionDenials { get; init; } = [];

    /// <summary>Verbrauch.</summary>
    public ClaudeUsage Usage { get; init; } = ClaudeUsage.Empty;
}
