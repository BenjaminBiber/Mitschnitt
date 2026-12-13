namespace Mitschnitt.Core.Abstractions;

/// <summary>Autostart-Einträge des Benutzers (Windows: <c>HKCU\Software\Microsoft\Windows\CurrentVersion\Run</c>).</summary>
public interface IRunKeyStore
{
    /// <summary>Befehlszeile des Eintrags oder null.</summary>
    string? Get(string name);

    /// <summary>Legt den Eintrag an oder überschreibt ihn.</summary>
    void Set(string name, string command);

    /// <summary>Entfernt den Eintrag; fehlt er, passiert nichts.</summary>
    void Delete(string name);
}
