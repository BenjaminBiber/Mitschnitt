namespace Mitschnitt.Core.Claude;

/// <summary>
/// Sorgt dafür, dass Steckbrief-Aktualisierungen nicht parallel zu den Claude-Aufrufen eines Laufs laufen:
/// Pipeline und Steckbrief-Dienst halten das Tor für die Dauer ihrer Arbeit.
/// </summary>
public sealed class ClaudeCallGate : IDisposable
{
    private readonly SemaphoreSlim _semaphore = new(1, 1);

    /// <summary>Ist das Tor gerade belegt?</summary>
    public bool IsBusy => _semaphore.CurrentCount == 0;

    /// <summary>Wartet, bis das Tor frei ist; die Rückgabe gibt es beim Entsorgen wieder frei.</summary>
    public async Task<IDisposable> EnterAsync(CancellationToken cancellationToken)
    {
        await _semaphore.WaitAsync(cancellationToken).ConfigureAwait(false);
        return new Release(_semaphore);
    }

    /// <inheritdoc />
    public void Dispose() => _semaphore.Dispose();

    private sealed class Release(SemaphoreSlim semaphore) : IDisposable
    {
        private int _released;

        public void Dispose()
        {
            if (Interlocked.Exchange(ref _released, 1) == 0)
            {
                semaphore.Release();
            }
        }
    }
}
