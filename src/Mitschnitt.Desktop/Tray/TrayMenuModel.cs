using Mitschnitt.Core.Tray;

namespace Mitschnitt.Desktop.Tray;

/// <summary>
/// Menü und Symbol nach contracts/ui-contract.md › Tray, abgeleitet aus <see cref="TrayPresentation"/>: dieselben
/// Punkte in derselben Reihenfolge wie in der WPF-App.
/// </summary>
public static class TrayMenuModel
{
    /// <summary>Text der Rückfrage beim Beenden während eines Laufs (wie in der WPF-App).</summary>
    public const string QuitWhileRunningQuestion =
        "Ein Lauf ist aktiv. Lauf wird beim nächsten Start fortgesetzt.\n\nMitschnitt trotzdem beenden?";

    /// <summary>Die Einträge in Anzeigereihenfolge.</summary>
    public static IReadOnlyList<TrayMenuEntry> Build(TrayPresentation presentation)
    {
        ArgumentNullException.ThrowIfNull(presentation);
        return
        [
            new("Öffnen", TrayAction.Open),
            new("Folge jetzt erzeugen", TrayAction.RunNow, presentation.CanStartRun),
            new("Letzte Folge abspielen", TrayAction.PlayLatest, presentation.HasLatestEpisode),
            TrayMenuEntry.Separator,
            new("Mitschnitt aktiv", TrayAction.ToggleEnabled, IsChecked: presentation.Enabled),
            new("Nach Updates suchen", TrayAction.CheckUpdates),
            TrayMenuEntry.Separator,
            new("Beenden", TrayAction.Quit),
        ];
    }

    /// <summary>Name der Symboldatei unter <c>Assets/</c> für den Zustand.</summary>
    public static string IconFile(TrayIconState state) => state switch
    {
        TrayIconState.Running => "tray-running.ico",
        TrayIconState.Error => "tray-error.ico",
        TrayIconState.Disabled => "tray-disabled.ico",
        _ => "tray-normal.ico",
    };
}
