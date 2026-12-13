using Mitschnitt.Platform.MacOS;

namespace Mitschnitt.Platform.Tests.MacOS;

/// <summary>Merkt sich Aufrufe und antwortet mit vorgegebenen Ergebnissen bzw. einem nachgebildeten Schlüsselbund.</summary>
public sealed class FakeProcessRunner : IProcessRunner
{
    public List<(string File, IReadOnlyList<string> Arguments, string? Input)> Calls { get; } = [];

    public Func<string, IReadOnlyList<string>, string?, ProcessRun> Respond { get; set; } = (_, _, _) => new ProcessRun(0, string.Empty, string.Empty);

    public ProcessRun Run(string fileName, IReadOnlyList<string> arguments, string? standardInput, TimeSpan timeout)
    {
        Calls.Add((fileName, arguments, standardInput));
        return Respond(fileName, arguments, standardInput);
    }
}
