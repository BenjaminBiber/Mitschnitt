namespace Mitschnitt.Core.Pipeline;

/// <summary>Antwort von <c>runs.get</c>: Lauf mit Schritten, Hinweisen und Verbrauch (contracts/webview-bridge.md).</summary>
public sealed record RunDetail
{
    /// <summary>Lauf.</summary>
    public required long Id { get; init; }

    /// <summary><c>PODCAST</c> oder <c>OVERVIEW</c>.</summary>
    public required string Kind { get; init; }

    /// <summary><c>SCHEDULED</c>, <c>CATCH_UP</c> oder <c>MANUAL</c>.</summary>
    public required string Trigger { get; init; }

    /// <summary>Zustand wie <c>runs.status</c>.</summary>
    public required string Status { get; init; }

    /// <summary>Termin, zu dem der Lauf gehört.</summary>
    public DateTimeOffset? ScheduledFor { get; init; }

    /// <summary>Beginn.</summary>
    public required DateTimeOffset StartedAt { get; init; }

    /// <summary>Ende.</summary>
    public DateTimeOffset? FinishedAt { get; init; }

    /// <summary>Verwendetes Claude-Profil.</summary>
    public string? ClaudeProfile { get; init; }

    /// <summary>Hinweise des Laufs.</summary>
    public required IReadOnlyList<string> Notes { get; init; }

    /// <summary>Checkpoints in Anlagereihenfolge.</summary>
    public required IReadOnlyList<RunStepView> Steps { get; init; }

    /// <summary>Claude-Verbrauch je Schritt in Vertragsreihenfolge.</summary>
    public required IReadOnlyList<RunStepUsage> Usage { get; init; }

    /// <summary>Entstandene Folge oder null.</summary>
    public long? EpisodeId { get; init; }
}
