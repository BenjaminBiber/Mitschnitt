namespace Mitschnitt.Core.Claude;

/// <summary>Ein laufender <c>claude</c>-Prozess.</summary>
public interface IClaudeProcess : IDisposable
{
    /// <summary>stdin als Bytestrom.</summary>
    Stream StandardInput { get; }

    /// <summary>stdout (UTF-8).</summary>
    TextReader StandardOutput { get; }

    /// <summary>stderr (UTF-8).</summary>
    TextReader StandardError { get; }

    /// <summary>Exit-Code; erst nach dem Ende gültig.</summary>
    int ExitCode { get; }

    /// <summary>Wartet auf das Prozessende.</summary>
    Task WaitForExitAsync(CancellationToken cancellationToken);

    /// <summary>Beendet den Prozess samt Kindprozessen.</summary>
    void KillTree();
}
