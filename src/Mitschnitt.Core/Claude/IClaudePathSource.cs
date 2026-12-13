namespace Mitschnitt.Core.Claude;

/// <summary>
/// Zusätzliche Verzeichnisse für die Suche nach <c>claude</c> und für dessen PATH, z. B. der PATH der Login-Shell
/// auf dem Mac (contracts/claude-aufruf.md › Programm finden).
/// </summary>
public interface IClaudePathSource
{
    /// <summary>Absolute Verzeichnisse in Suchreihenfolge; leer, wenn es keine gibt.</summary>
    IReadOnlyList<string> Directories();
}
