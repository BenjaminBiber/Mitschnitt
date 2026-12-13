using Mitschnitt.Core.Claude;

namespace Mitschnitt.Core.Tests.Fakes;

/// <summary>
/// <see cref="IClaudeRunner"/> für Tests paralleler Schritte: hält jeden Aufruf an, bis <paramref name="expected"/>
/// Aufrufe gleichzeitig laufen (höchstens 2 s), misst die höchste Zahl gleichzeitiger Aufrufe und antwortet über
/// <paramref name="respond"/>.
/// </summary>
public sealed class ConcurrencyClaudeRunner(int expected, Func<ClaudeRequest, ClaudeOutcome> respond) : IClaudeRunner
{
    private readonly object _lock = new();
    private readonly TaskCompletionSource _reached = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private int _running;

    /// <summary>Höchste Zahl gleichzeitiger Aufrufe.</summary>
    public int MaxConcurrent { get; private set; }

    /// <summary>Alle Anfragen.</summary>
    public List<ClaudeRequest> Requests { get; } = [];

    public async Task<ClaudeOutcome> RunAsync(ClaudeRequest request, CancellationToken cancellationToken)
    {
        lock (_lock)
        {
            Requests.Add(request);
            _running++;
            MaxConcurrent = Math.Max(MaxConcurrent, _running);
            if (_running >= expected)
            {
                _reached.TrySetResult();
            }
        }

        try
        {
            await Task.WhenAny(_reached.Task, Task.Delay(TimeSpan.FromSeconds(2), cancellationToken));
            await Task.Delay(20, cancellationToken);
            return respond(request);
        }
        finally
        {
            lock (_lock)
            {
                _running--;
            }
        }
    }
}
