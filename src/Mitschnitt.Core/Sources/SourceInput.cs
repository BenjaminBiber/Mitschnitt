namespace Mitschnitt.Core.Sources;

/// <summary>
/// Eingabe aus der Oberfläche für eine neue oder geänderte Quelle; Showcase null = Voreinstellung des Typs.
/// <paramref name="Unblock"/> hebt Sperren, die die Quelle treffen, vor dem Speichern auf.
/// </summary>
public sealed record SourceInput(string? Value, string? Label = null, bool? IsShowcaseSource = null, bool Unblock = false);
