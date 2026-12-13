namespace Mitschnitt.Host.Abstractions;

/// <summary>Dock-Symbol (macOS): sichtbar, solange das Fenster offen ist; ohne Fenster bleibt nur die Menüleiste.</summary>
public interface IDockIcon
{
    /// <summary>Zeigt oder versteckt das Symbol; nur auf dem UI-Thread.</summary>
    void SetVisible(bool visible);
}
