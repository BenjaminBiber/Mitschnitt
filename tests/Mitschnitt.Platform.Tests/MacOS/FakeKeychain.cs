using System.Text.RegularExpressions;
using Mitschnitt.Platform.MacOS;

namespace Mitschnitt.Platform.Tests.MacOS;

/// <summary>Bildet <c>security</c> für einen Eintrag nach: find (44 wenn leer), <c>-i</c> mit add, delete.</summary>
public sealed partial class FakeKeychain
{
    public string? Stored { get; set; }

    public int ReadExitCode { get; set; }

    public ProcessRun Handle(string file, IReadOnlyList<string> args, string? input)
    {
        Assert.Equal("/usr/bin/security", file);
        switch (args[0])
        {
            case "find-generic-password":
                if (ReadExitCode != 0)
                {
                    return new ProcessRun(ReadExitCode, string.Empty, "Fehler");
                }

                return Stored is null ? new ProcessRun(44, string.Empty, "not found") : new ProcessRun(0, Stored + "\n", string.Empty);
            case "-i":
                Stored = AddValue().Match(input!).Groups[1].Value;
                return new ProcessRun(0, string.Empty, string.Empty);
            case "delete-generic-password":
                var existed = Stored is not null;
                Stored = null;
                return new ProcessRun(existed ? 0 : 44, string.Empty, string.Empty);
            default:
                throw new InvalidOperationException(args[0]);
        }
    }

    [GeneratedRegex("-w \"([^\"]*)\"\\n$")]
    private static partial Regex AddValue();
}
