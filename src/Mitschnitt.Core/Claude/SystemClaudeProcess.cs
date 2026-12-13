using System.Diagnostics;

namespace Mitschnitt.Core.Claude;

/// <summary>Hülle um einen echten <see cref="Process"/>.</summary>
internal sealed class SystemClaudeProcess(Process process) : IClaudeProcess
{
    private readonly Process _process = process;

    public Stream StandardInput => _process.StandardInput.BaseStream;

    public TextReader StandardOutput => _process.StandardOutput;

    public TextReader StandardError => _process.StandardError;

    public int ExitCode => _process.ExitCode;

    public Task WaitForExitAsync(CancellationToken cancellationToken) => _process.WaitForExitAsync(cancellationToken);

    public void KillTree()
    {
        try
        {
            _process.Kill(entireProcessTree: true);
        }
        catch (InvalidOperationException)
        {
            // Prozess ist bereits beendet.
        }
    }

    public void Dispose() => _process.Dispose();
}
