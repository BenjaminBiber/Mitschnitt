using System.Net;
using System.Net.Sockets;
using Microsoft.Extensions.Time.Testing;
using Mitschnitt.Core.Sources;

namespace Mitschnitt.Core.Tests.Sources;

public class StaggeredConnectTests
{
    private static readonly IPAddress V6A = IPAddress.Parse("2001:db8::1");
    private static readonly IPAddress V6B = IPAddress.Parse("2001:db8::2");
    private static readonly IPAddress V4A = IPAddress.Parse("192.0.2.1");
    private static readonly IPAddress V4B = IPAddress.Parse("192.0.2.2");
    private static readonly TimeSpan Stagger = TimeSpan.FromMilliseconds(250);
    private static readonly TimeSpan Guard = TimeSpan.FromSeconds(5);

    [Fact]
    public void Interleave_wechselt_die_Familie_und_beginnt_mit_der_ersten()
    {
        Assert.Equal([V6A, V4A, V6B, V4B], StaggeredConnect.Interleave([V6A, V6B, V4A, V4B]));
        Assert.Equal([V4A, V6A, V4B], StaggeredConnect.Interleave([V4A, V4B, V6A]));
        Assert.Empty(StaggeredConnect.Interleave([]));
    }

    [Fact]
    public async Task Erste_Adresse_verbindet_sofort_die_zweite_wird_nicht_versucht()
    {
        var started = new List<IPAddress>();

        var result = await StaggeredConnect.RaceAsync(
            [V6A, V4A],
            (a, _) => { started.Add(a); return Task.FromResult(new Connection(a)); },
            Stagger,
            new FakeTimeProvider(),
            TestContext.Current.CancellationToken);

        Assert.Equal(V6A, result.Address);
        Assert.Equal([V6A], started);
    }

    [Fact]
    public async Task Haengt_die_erste_Adresse_gewinnt_nach_der_Staffel_die_zweite()
    {
        var time = new FakeTimeProvider();
        var hanging = new TaskCompletionSource<Connection>();
        CancellationToken hangingToken = default;

        var race = StaggeredConnect.RaceAsync(
            [V6A, V4A],
            (a, token) =>
            {
                if (a.Equals(V6A))
                {
                    hangingToken = token;
                    return hanging.Task;
                }

                return Task.FromResult(new Connection(a));
            },
            Stagger,
            time,
            TestContext.Current.CancellationToken);

        Assert.False(race.IsCompleted);
        time.Advance(Stagger);
        var result = await race.WaitAsync(Guard, TestContext.Current.CancellationToken);

        Assert.Equal(V4A, result.Address);
        Assert.True(hangingToken.IsCancellationRequested);

        var late = new Connection(V6A);
        hanging.SetResult(late);
        Assert.True(late.Disposed);
    }

    [Fact]
    public async Task Scheitert_die_erste_Adresse_kommt_die_zweite_ohne_Wartezeit()
    {
        var result = await StaggeredConnect.RaceAsync(
            [V6A, V4A],
            (a, _) => a.Equals(V6A)
                ? Task.FromException<Connection>(new SocketException((int)SocketError.NetworkUnreachable))
                : Task.FromResult(new Connection(a)),
            Stagger,
            new FakeTimeProvider(),
            TestContext.Current.CancellationToken).WaitAsync(Guard, TestContext.Current.CancellationToken);

        Assert.Equal(V4A, result.Address);
    }

    [Fact]
    public async Task Scheitern_alle_kommt_der_erste_Fehler()
    {
        var error = await Assert.ThrowsAsync<SocketException>(() => StaggeredConnect.RaceAsync(
            [V6A, V4A],
            (a, _) => Task.FromException<Connection>(new SocketException(
                (int)(a.Equals(V6A) ? SocketError.NetworkUnreachable : SocketError.ConnectionRefused))),
            Stagger,
            new FakeTimeProvider(),
            TestContext.Current.CancellationToken).WaitAsync(Guard, TestContext.Current.CancellationToken));

        Assert.Equal(SocketError.NetworkUnreachable, error.SocketErrorCode);
    }

    private sealed class Connection(IPAddress address) : IDisposable
    {
        public IPAddress Address { get; } = address;

        public bool Disposed { get; private set; }

        public void Dispose() => Disposed = true;
    }
}
