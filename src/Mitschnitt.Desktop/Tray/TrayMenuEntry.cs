namespace Mitschnitt.Desktop.Tray;

/// <summary>Ein Eintrag im Symbol-Menü, unabhängig von Avalonia.</summary>
/// <param name="Header">Beschriftung; leer bei einer Trennlinie.</param>
/// <param name="Action">Ausgelöste Aktion; <see cref="TrayAction.None"/> bei einer Trennlinie.</param>
/// <param name="IsEnabled">Anklickbar.</param>
/// <param name="IsChecked">Haken bei einem Umschalter, sonst <c>null</c>.</param>
public sealed record TrayMenuEntry(string Header, TrayAction Action, bool IsEnabled = true, bool? IsChecked = null)
{
    /// <summary>Trennlinie.</summary>
    public static TrayMenuEntry Separator { get; } = new(string.Empty, TrayAction.None, IsEnabled: false);

    /// <summary>Ist eine Trennlinie.</summary>
    public bool IsSeparator => Action == TrayAction.None;
}
