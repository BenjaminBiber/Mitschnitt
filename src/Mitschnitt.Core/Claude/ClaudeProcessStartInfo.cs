namespace Mitschnitt.Core.Claude;

/// <summary>Startdaten eines <c>claude</c>-Prozesses.</summary>
/// <param name="FileName">Pfad zum Programm.</param>
/// <param name="Arguments">Argumente, unverändert übergeben.</param>
/// <param name="WorkingDirectory">Arbeitsordner.</param>
/// <param name="Profile">Konto; bestimmt <c>CLAUDE_CONFIG_DIR</c> (<see cref="ClaudeEnvironment"/>).</param>
public sealed record ClaudeProcessStartInfo(
    string FileName, IReadOnlyList<string> Arguments, string WorkingDirectory, ClaudeProfile Profile);
