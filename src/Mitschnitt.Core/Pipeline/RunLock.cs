using Microsoft.Data.Sqlite;
using Mitschnitt.Core.Storage.Repositories;

namespace Mitschnitt.Core.Pipeline;

/// <summary>
/// Ein Lauf gleichzeitig (research R10): <see cref="SemaphoreSlim"/> im Prozess plus partieller Unique-Index
/// <c>ux_runs_single_active</c> in der Datenbank.
/// </summary>
public sealed class RunLock(RunRepository runs)
{
    private const int SqliteConstraint = 19;

    private readonly RunRepository _runs = runs ?? throw new ArgumentNullException(nameof(runs));
    private readonly SemaphoreSlim _gate = new(1, 1);

    /// <summary>Ein Lauf wird in diesem Prozess gerade ausgeführt.</summary>
    public bool IsHeld => _gate.CurrentCount == 0;

    /// <summary>Belegt die Sperre im Prozess, ohne zu warten.</summary>
    /// <returns>Freigabe beim Dispose, oder null, wenn schon ein Lauf ausgeführt wird.</returns>
    public IDisposable? TryEnter() => _gate.Wait(0) ? new Lease(_gate) : null;

    /// <summary>Legt <paramref name="run"/> an, sofern in der Datenbank kein Lauf <c>RUNNING</c> oder <c>PAUSED</c> ist.</summary>
    /// <returns>ID des neuen Laufs oder null.</returns>
    public long? TryAdd(Run run)
    {
        ArgumentNullException.ThrowIfNull(run);
        try
        {
            return _runs.Add(run);
        }
        catch (SqliteException ex) when (ex.SqliteErrorCode == SqliteConstraint)
        {
            return null;
        }
    }

    private sealed class Lease(SemaphoreSlim gate) : IDisposable
    {
        private SemaphoreSlim? _gate = gate;

        public void Dispose() => Interlocked.Exchange(ref _gate, null)?.Release();
    }
}
