namespace Mitschnitt.Desktop.Tray;

/// <summary>Was ein Eintrag im Symbol-Menü auslöst (contracts/ui-contract.md › Tray).</summary>
public enum TrayAction
{
    /// <summary>Trennlinie, löst nichts aus.</summary>
    None,

    /// <summary>„Öffnen“.</summary>
    Open,

    /// <summary>„Folge jetzt erzeugen“.</summary>
    RunNow,

    /// <summary>„Letzte Folge abspielen“.</summary>
    PlayLatest,

    /// <summary>„Mitschnitt aktiv“ umschalten.</summary>
    ToggleEnabled,

    /// <summary>„Nach Updates suchen“.</summary>
    CheckUpdates,

    /// <summary>„Beenden“.</summary>
    Quit,
}
