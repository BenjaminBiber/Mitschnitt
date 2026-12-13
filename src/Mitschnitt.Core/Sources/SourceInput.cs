namespace Mitschnitt.Core.Sources;

/// <summary>Eingabe aus der Oberfläche für eine neue oder geänderte Quelle; Showcase null = Voreinstellung des Typs.</summary>
public sealed record SourceInput(string? Value, string? Label = null, bool? IsShowcaseSource = null);
