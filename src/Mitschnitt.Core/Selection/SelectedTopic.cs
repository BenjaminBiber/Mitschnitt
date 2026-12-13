namespace Mitschnitt.Core.Selection;

/// <summary>Gewählter Kandidat mit Position in der Folge; Position 1 ist das Hauptthema.</summary>
public sealed record SelectedTopic(long Id, bool IsMain, int Position);
