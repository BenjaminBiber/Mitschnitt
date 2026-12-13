using System.ComponentModel;
using System.Diagnostics;

namespace Mitschnitt.Platform.MacOS;

/// <summary>Startet Systemprogramme als Kindprozess ohne Shell, mit Frist.</summary>
public sealed class SystemProcessRunner : IProcessRunner
{
    /// <inheritdoc />
    public ProcessRun Run(string fileName, IReadOnlyList<string> arguments, string? standardInput, TimeSpan timeout)
    {
        ArgumentNullException.ThrowIfNull(arguments);
        var psi = new ProcessStartInfo(fileName)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        foreach (var argument in arguments)
        {
            psi.ArgumentList.Add(argument);
        }

        Process process;
        try
        {
            process = Process.Start(psi) ?? throw new InvalidOperationException($"{fileName} startete nicht.");
        }
        catch (Win32Exception ex)
        {
            return new ProcessRun(-1, string.Empty, ex.Message);
        }

        using (process)
        {
            var stdout = process.StandardOutput.ReadToEndAsync();
            var stderr = process.StandardError.ReadToEndAsync();
            if (standardInput is not null)
            {
                process.StandardInput.Write(standardInput);
            }

            process.StandardInput.Close();
            if (!process.WaitForExit(timeout))
            {
                process.Kill(entireProcessTree: true);
                return new ProcessRun(-1, string.Empty, string.Empty, TimedOut: true);
            }

            process.WaitForExit();
            return new ProcessRun(process.ExitCode, stdout.GetAwaiter().GetResult(), stderr.GetAwaiter().GetResult());
        }
    }
}
