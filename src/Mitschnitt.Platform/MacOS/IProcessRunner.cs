namespace Mitschnitt.Platform.MacOS;

/// <summary>Startet Systemprogramme (<c>security</c>, <c>open</c>, <c>osascript</c>, die Login-Shell); in Tests ersetzt.</summary>
public interface IProcessRunner
{
    /// <summary>
    /// Startet <paramref name="fileName"/> mit <paramref name="arguments"/> (einzeln übergeben, nie als Befehlszeile),
    /// schreibt <paramref name="standardInput"/> und wartet höchstens <paramref name="timeout"/>.
    /// </summary>
    ProcessRun Run(string fileName, IReadOnlyList<string> arguments, string? standardInput, TimeSpan timeout);
}
