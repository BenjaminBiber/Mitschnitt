namespace Mitschnitt.Core.Pipeline;

/// <summary>Verteilt den Fortschritt des laufenden Laufs an Oberfläche und Benachrichtigungen; threadsicher.</summary>
public sealed class ProgressReporter
{
    private readonly Lock _gate = new();
    private RunProgress? _current;

    /// <summary>Wird bei jeder Änderung aufgerufen, auf dem Thread des Laufs.</summary>
    public event EventHandler<RunProgress>? Changed;

    /// <summary>Letzter gemeldeter Stand oder null.</summary>
    public RunProgress? Current
    {
        get
        {
            lock (_gate)
            {
                return _current;
            }
        }
    }

    /// <summary>Meldet einen neuen Stand.</summary>
    public void Report(RunProgress progress)
    {
        ArgumentNullException.ThrowIfNull(progress);
        lock (_gate)
        {
            _current = progress;
        }

        Changed?.Invoke(this, progress);
    }
}
