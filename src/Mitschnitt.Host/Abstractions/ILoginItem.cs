namespace Mitschnitt.Host.Abstractions;

/// <summary>
/// Autostart beim Anmelden, gestartet mit <c>--background</c> (contracts/ui-contract.md › Kommandozeile). Windows:
/// Eintrag unter <c>HKCU\…\Run</c>; macOS: LaunchAgent in <c>~/Library/LaunchAgents</c>.
/// </summary>
public interface ILoginItem
{
    /// <summary>Legt den Eintrag an bzw. korrigiert ihn oder entfernt ihn.</summary>
    void Apply(bool enabled);
}
