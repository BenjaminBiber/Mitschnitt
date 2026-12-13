namespace Mitschnitt.Core.Updates;

/// <summary>Neuere Version, die der Update-Dienst gefunden hat.</summary>
/// <param name="Version">Versionsnummer, z. B. <c>0.2.0</c>.</param>
/// <param name="Notes">Release-Hinweise (Markdown) oder <c>null</c>.</param>
public sealed record AvailableUpdate(string Version, string? Notes);
