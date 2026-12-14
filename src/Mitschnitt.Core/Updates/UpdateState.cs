namespace Mitschnitt.Core.Updates;

/// <summary>Zustand für die Oberfläche (Bereich „Über &amp; Updates“).</summary>
/// <param name="Status">Phase des Vorgangs.</param>
/// <param name="CurrentVersion">Installierte Version.</param>
/// <param name="AvailableVersion">Gefundene neuere Version, sonst <c>null</c>.</param>
/// <param name="Notes">Release-Hinweise der gefundenen Version.</param>
/// <param name="Progress">Download-Fortschritt in Prozent, nur bei <see cref="UpdateStatus.Downloading"/>.</param>
/// <param name="Error">Meldung bei <see cref="UpdateStatus.Error"/>.</param>
/// <param name="CheckedAt">Zeitpunkt der letzten erfolgreichen Prüfung.</param>
public sealed record UpdateState(
    UpdateStatus Status,
    string CurrentVersion,
    string? AvailableVersion = null,
    string? Notes = null,
    int Progress = 0,
    string? Error = null,
    DateTimeOffset? CheckedAt = null);
