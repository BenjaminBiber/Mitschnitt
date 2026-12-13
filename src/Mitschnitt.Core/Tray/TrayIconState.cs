namespace Mitschnitt.Core.Tray;

/// <summary>Zustand des Tray-Icons (contracts/ui-contract.md › Tray).</summary>
public enum TrayIconState
{
    /// <summary>Bereit, nächster Termin geplant.</summary>
    Normal,

    /// <summary>Ein Lauf ist aktiv oder pausiert.</summary>
    Running,

    /// <summary>Letzter Lauf abgebrochen oder blockiert (z. B. Anmeldung nötig).</summary>
    Error,

    /// <summary>Hauptschalter aus.</summary>
    Disabled,
}
