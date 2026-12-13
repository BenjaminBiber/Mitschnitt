namespace Mitschnitt.Core.Claude;

/// <summary>Startet <c>claude</c>-Prozesse; in Tests durch einen Fake ersetzt.</summary>
public interface IClaudeProcessStarter
{
    /// <summary>Startet den Prozess; wirft <see cref="System.ComponentModel.Win32Exception"/>, wenn er nicht startbar ist.</summary>
    IClaudeProcess Start(ClaudeProcessStartInfo startInfo);
}
