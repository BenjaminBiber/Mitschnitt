using System.ComponentModel;
using Mitschnitt.Core.Claude;

namespace Mitschnitt.Core.Tests.Fakes;

/// <summary>Prozessstarter, der je Start einen <see cref="FakeClaudeProcess"/> liefert und die Starts festhält.</summary>
public sealed class FakeClaudeProcessStarter(Func<ClaudeProcessStartInfo, FakeClaudeProcess> respond) : IClaudeProcessStarter
{
    /// <summary>Alle Startdaten in Reihenfolge.</summary>
    public List<ClaudeProcessStartInfo> Started { get; } = [];

    /// <summary>Alle gelieferten Prozesse in Reihenfolge.</summary>
    public List<FakeClaudeProcess> Processes { get; } = [];

    /// <summary>Jeder Start liefert dieselbe Ausgabe.</summary>
    public static FakeClaudeProcessStarter Returning(string stdout, string stderr = "", int exitCode = 0) =>
        new(_ => new FakeClaudeProcess(stdout, stderr, exitCode));

    /// <summary>Jeder Start scheitert wie bei einem fehlenden Programm.</summary>
    public static FakeClaudeProcessStarter Failing() =>
        new(_ => throw new Win32Exception(2, "Das System kann die angegebene Datei nicht finden."));

    public IClaudeProcess Start(ClaudeProcessStartInfo startInfo)
    {
        Started.Add(startInfo);
        var process = respond(startInfo);
        Processes.Add(process);
        return process;
    }
}
