namespace Mitschnitt.Core.Settings;

/// <summary>Aufruf des lokalen <c>claude</c>-Prozesses.</summary>
public sealed record ClaudeSettings
{
    /// <summary>"standard" oder Name eines MCACC-Profils unter ~/.mcacc/profiles.</summary>
    public string Profile { get; init; } = "standard";

    /// <summary>Pfad zur ausführbaren Datei; leer heißt Suche im PATH.</summary>
    public string? ExecutablePath { get; init; }
}
