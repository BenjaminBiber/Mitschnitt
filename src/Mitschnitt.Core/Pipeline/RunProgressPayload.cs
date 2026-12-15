using Mitschnitt.Core.Storage.Repositories;

namespace Mitschnitt.Core.Pipeline;

/// <summary>Nutzdaten der Ereignisse <c>run.progress</c> und von <c>status.get</c> zum aktiven Lauf (contracts/webview-bridge.md).</summary>
public sealed record RunProgressPayload
{
    /// <summary>Lauf.</summary>
    public required long RunId { get; init; }

    /// <summary>Laufart <c>PODCAST</c> oder <c>OVERVIEW</c>.</summary>
    public string Kind { get; init; } = "PODCAST";

    /// <summary>Zustand des Laufs, z. B. <c>RUNNING</c> oder <c>PAUSED</c>.</summary>
    public required string Status { get; init; }

    /// <summary>Aktueller Schritt oder null.</summary>
    public string? Step { get; init; }

    /// <summary>Teilfortschritt wie <c>3/6</c>.</summary>
    public string? Item { get; init; }

    /// <summary>Zustand des Schritts.</summary>
    public string? StepStatus { get; init; }

    /// <summary>Hinweis, z. B. Grund einer Pause.</summary>
    public string? Message { get; init; }

    /// <summary>Überträgt einen gemeldeten Stand.</summary>
    public static RunProgressPayload From(RunProgress progress)
    {
        ArgumentNullException.ThrowIfNull(progress);
        return new RunProgressPayload
        {
            RunId = progress.RunId,
            Kind = DbValue.FromEnum(progress.Kind),
            Status = DbValue.FromEnum(progress.RunStatus),
            Step = progress.Step,
            Item = progress.Item,
            StepStatus = progress.StepStatus is { } status ? DbValue.FromEnum(status) : null,
            Message = progress.Message,
        };
    }
}
