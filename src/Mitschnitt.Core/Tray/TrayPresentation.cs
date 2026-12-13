namespace Mitschnitt.Core.Tray;

/// <summary>Icon-Zustand, Tooltip und Menüzustand des Trays.</summary>
/// <param name="State">Icon-Zustand.</param>
/// <param name="ToolTip">Tooltip, z. B. „Mitschnitt – nächste Folge Di 06:00“.</param>
/// <param name="CanStartRun">„Folge jetzt erzeugen“ ist aktiv.</param>
/// <param name="Enabled">Haken an „Mitschnitt aktiv“.</param>
/// <param name="HasLatestEpisode">„Letzte Folge abspielen“ ist aktiv.</param>
public sealed record TrayPresentation(TrayIconState State, string ToolTip, bool CanStartRun, bool Enabled, bool HasLatestEpisode);
