namespace Mitschnitt.Core.Sources;

/// <summary>Ergebnis einer Erreichbarkeitsprüfung; die Meldung nennt nie die Adresse.</summary>
/// <param name="Ok">Erreichbar und lesbar.</param>
/// <param name="Message">Kurze Meldung für die Oberfläche.</param>
public sealed record ProbeResult(bool Ok, string Message);
