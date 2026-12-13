namespace Mitschnitt.Core.Claude;

/// <summary>Ergebnis von <c>claude.check</c>: Vorprüfung mit verständlichem Text und Anleitung für die Oberfläche.</summary>
public sealed record ClaudeCheck
{
    /// <summary>Claude ist mit dem Konto nutzbar.</summary>
    public required bool Ok { get; init; }

    /// <summary>Klassifikation, z. B. <c>Ok</c>, <c>Auth</c>, <c>NotInstalled</c>.</summary>
    public required string Status { get; init; }

    /// <summary>Geprüftes Konto (<c>standard</c> oder MCACC-Profilname).</summary>
    public required string Profile { get; init; }

    /// <summary>Version der CLI, falls ermittelt.</summary>
    public string? Version { get; init; }

    /// <summary>Was passiert ist, in einem Satz.</summary>
    public required string Message { get; init; }

    /// <summary>Was der Nutzer tun kann; bei Erfolg null.</summary>
    public string? Hint { get; init; }

    /// <summary>Technische Meldung der CLI, falls vorhanden.</summary>
    public string? Detail { get; init; }
}
