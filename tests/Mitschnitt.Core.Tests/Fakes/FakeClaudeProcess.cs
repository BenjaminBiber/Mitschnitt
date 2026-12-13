using System.Text;
using Mitschnitt.Core.Claude;

namespace Mitschnitt.Core.Tests.Fakes;

/// <summary>Prozess mit fester Ausgabe; mit <c>hang</c> endet er erst durch <see cref="KillTree"/>.</summary>
public sealed class FakeClaudeProcess(string stdout = "", string stderr = "", int exitCode = 0, bool hang = false) : IClaudeProcess
{
    private readonly MemoryStream _stdin = new();
    private readonly TaskCompletionSource _killed = new(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <summary>Was über stdin ankam (UTF-8).</summary>
    public string Input => Encoding.UTF8.GetString(_stdin.ToArray());

    /// <summary>stdin wurde geschlossen.</summary>
    public bool InputClosed => !_stdin.CanWrite;

    /// <summary><see cref="KillTree"/> wurde aufgerufen.</summary>
    public bool Killed { get; private set; }

    /// <summary><see cref="Dispose"/> wurde aufgerufen.</summary>
    public bool Disposed { get; private set; }

    public Stream StandardInput => _stdin;

    public TextReader StandardOutput { get; } = new StringReader(stdout);

    public TextReader StandardError { get; } = new StringReader(stderr);

    public int ExitCode { get; } = exitCode;

    public Task WaitForExitAsync(CancellationToken cancellationToken) =>
        hang ? _killed.Task.WaitAsync(cancellationToken) : Task.CompletedTask;

    public void KillTree()
    {
        Killed = true;
        _killed.TrySetResult();
    }

    public void Dispose() => Disposed = true;
}
