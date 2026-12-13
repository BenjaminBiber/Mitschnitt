using System.Diagnostics;
using System.Text;

namespace Mitschnitt.Core.Claude;

/// <summary>Startet <c>claude</c> als echten Kindprozess mit bereinigter Umgebung.</summary>
public sealed class SystemClaudeProcessStarter : IClaudeProcessStarter
{
    private static readonly Encoding _utf8 = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);

    /// <inheritdoc />
    public IClaudeProcess Start(ClaudeProcessStartInfo startInfo)
    {
        ArgumentNullException.ThrowIfNull(startInfo);
        var psi = new ProcessStartInfo(startInfo.FileName)
        {
            WorkingDirectory = startInfo.WorkingDirectory,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardInputEncoding = _utf8,
            StandardOutputEncoding = _utf8,
            StandardErrorEncoding = _utf8,
        };
        foreach (var argument in startInfo.Arguments)
        {
            psi.ArgumentList.Add(argument);
        }

        ClaudeEnvironment.Apply(psi.Environment, startInfo.Profile);
        var process = Process.Start(psi) ?? throw new InvalidOperationException("claude-Prozess wurde nicht gestartet.");
        return new SystemClaudeProcess(process);
    }
}
