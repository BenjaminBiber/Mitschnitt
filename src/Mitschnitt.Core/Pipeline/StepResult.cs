namespace Mitschnitt.Core.Pipeline;

/// <summary>Ergebnis eines Schritts oder eines Elements; <see cref="Output"/> wird als JSON im Checkpoint gespeichert.</summary>
public sealed record StepResult
{
    private StepResult(StepResultKind kind, string? output, string? message)
    {
        Kind = kind;
        Output = output;
        Message = message;
    }

    /// <summary>Ausgang.</summary>
    public StepResultKind Kind { get; }

    /// <summary>JSON-Ergebnis zur Wiederverwendung bei Fortsetzung.</summary>
    public string? Output { get; }

    /// <summary>Grund bei <see cref="StepResultKind.Skipped"/> oder verständliche Ursache bei <see cref="StepResultKind.Failed"/>.</summary>
    public string? Message { get; }

    /// <summary>Erledigt mit optionalem Ergebnis.</summary>
    public static StepResult Done(string? output = null) => new(StepResultKind.Done, output, null);

    /// <summary>Übersprungen mit Grund.</summary>
    public static StepResult Skipped(string? reason = null) => new(StepResultKind.Skipped, null, reason);

    /// <summary>Endgültig fehlgeschlagen.</summary>
    public static StepResult Failed(string error)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(error);
        return new(StepResultKind.Failed, null, error);
    }

    /// <summary>Erledigt, aber kein Thema gewählt: nur noch <see cref="PipelineSteps.Finalize"/> folgt.</summary>
    public static StepResult Nothing(string? output = null) => new(StepResultKind.Nothing, output, null);
}
