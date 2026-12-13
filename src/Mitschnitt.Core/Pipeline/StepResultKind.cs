namespace Mitschnitt.Core.Pipeline;

/// <summary>Ausgang eines Schritts oder eines Elements.</summary>
public enum StepResultKind
{
    /// <summary>Erledigt.</summary>
    Done,

    /// <summary>Übersprungen, z. B. ohne Steckbriefe.</summary>
    Skipped,

    /// <summary>Endgültig fehlgeschlagen; als Schritt beendet das den Lauf mit <c>FAILED</c>.</summary>
    Failed,

    /// <summary>Erledigt, aber Flaute: es folgt nur noch <see cref="PipelineSteps.Finalize"/>, der Lauf endet mit <c>NOTHING</c>.</summary>
    Nothing,
}
