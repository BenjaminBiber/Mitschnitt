using System.Net;
using System.Net.Sockets;
using System.Runtime.ExceptionServices;

namespace Mitschnitt.Core.Sources;

/// <summary>
/// Verbindungsaufbau über mehrere Adressen nach Art von „Happy Eyeballs“ (RFC 8305): Die nächste Adresse kommt dran,
/// sobald die vorige scheitert oder nach <c>stagger</c> noch nicht verbunden ist; die erste Verbindung gewinnt.
/// .NET probiert die Adressen sonst nacheinander und hängt an einer toten IPv6-Adresse bis zum Zeitlimit des Clients
/// (etwa kaack-terminhandel.de), während Browser und curl längst über IPv4 verbunden sind.
/// </summary>
public static class StaggeredConnect
{
    /// <summary>Adressen abwechselnd nach Familie, beginnend mit der Familie der ersten; sonst in der Reihenfolge des Resolvers.</summary>
    public static IReadOnlyList<IPAddress> Interleave(IReadOnlyList<IPAddress> addresses)
    {
        ArgumentNullException.ThrowIfNull(addresses);
        if (addresses.Count == 0)
        {
            return [];
        }

        var first = addresses[0].AddressFamily;
        var preferred = new Queue<IPAddress>(addresses.Where(a => a.AddressFamily == first));
        var others = new Queue<IPAddress>(addresses.Where(a => a.AddressFamily != first));
        var result = new List<IPAddress>(addresses.Count);
        while (preferred.Count > 0 || others.Count > 0)
        {
            if (preferred.TryDequeue(out var p))
            {
                result.Add(p);
            }

            if (others.TryDequeue(out var o))
            {
                result.Add(o);
            }
        }

        return result;
    }

    /// <summary>
    /// Startet <paramref name="connect"/> gestaffelt für die Adressen und liefert die erste gelungene Verbindung.
    /// Die übrigen Versuche werden abgebrochen, später doch gelungene Verbindungen verworfen.
    /// Scheitern alle, wird der erste Fehler weitergereicht.
    /// </summary>
    public static async Task<T> RaceAsync<T>(
        IReadOnlyList<IPAddress> addresses,
        Func<IPAddress, CancellationToken, Task<T>> connect,
        TimeSpan stagger,
        TimeProvider time,
        CancellationToken cancellationToken = default)
        where T : class, IDisposable
    {
        ArgumentNullException.ThrowIfNull(addresses);
        ArgumentNullException.ThrowIfNull(connect);
        ArgumentNullException.ThrowIfNull(time);
        if (addresses.Count == 0)
        {
            throw new SocketException((int)SocketError.HostNotFound);
        }

        using var attempts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        var pending = new List<Task<T>>();
        var errors = new List<Exception>();
        var next = 0;
        try
        {
            while (true)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (next < addresses.Count)
                {
                    pending.Add(connect(addresses[next++], attempts.Token));
                }

                if (pending.Count == 0)
                {
                    break;
                }

                var waitFor = new List<Task>(pending);
                Task? delay = null;
                if (next < addresses.Count)
                {
                    delay = Task.Delay(stagger, time, attempts.Token);
                    waitFor.Add(delay);
                }

                var done = await Task.WhenAny(waitFor).ConfigureAwait(false);
                if (done == delay)
                {
                    continue;
                }

                var attempt = (Task<T>)done;
                pending.Remove(attempt);
                if (attempt.IsCompletedSuccessfully)
                {
                    return attempt.Result;
                }

                errors.Add(attempt.Exception?.InnerException ?? new OperationCanceledException());
            }
        }
        finally
        {
            await attempts.CancelAsync().ConfigureAwait(false);
            foreach (var loser in pending)
            {
                _ = loser.ContinueWith(
                    t =>
                    {
                        if (t.IsCompletedSuccessfully)
                        {
                            t.Result.Dispose();
                        }
                    },
                    CancellationToken.None,
                    TaskContinuationOptions.ExecuteSynchronously,
                    TaskScheduler.Default);
            }
        }

        ExceptionDispatchInfo.Capture(errors[0]).Throw();
        throw errors[0];
    }
}
