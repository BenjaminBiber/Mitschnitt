namespace Mitschnitt.Core.Projects;

/// <summary>Ergebnis eines gefilterten Lese-Schnappschusses eines Projektordners (research.md › R4).</summary>
/// <param name="TargetDirectory">Arbeitsordner, in den der Schnappschuss kopiert wurde.</param>
/// <param name="Files">Relative Pfade der kopierten Dateien (mit <c>/</c>), sortiert; ohne die Baumdatei.</param>
/// <param name="TotalBytes">Summe der kopierten Dateigrößen ohne Baumdatei.</param>
/// <param name="Hash">SHA-256 (hex, klein) über Baum und kopierte Inhalte; Wert für Projekt.snapshot_hash.</param>
public sealed record ProjectSnapshot(string TargetDirectory, IReadOnlyList<string> Files, long TotalBytes, string Hash);
