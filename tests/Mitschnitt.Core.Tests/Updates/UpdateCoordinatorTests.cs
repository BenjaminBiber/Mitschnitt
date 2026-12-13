using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using Mitschnitt.Core.Updates;

namespace Mitschnitt.Core.Tests.Updates;

public sealed class UpdateCoordinatorTests
{
    private readonly FakeUpdateClient _client = new();
    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 12, 10, 8, 0, 0, TimeSpan.Zero));

    private UpdateCoordinator Create() => new(_client, "0.1.0", _time, NullLogger<UpdateCoordinator>.Instance);

    [Fact]
    public void Ohne_Installer_sind_Updates_nicht_moeglich()
    {
        _client.IsInstalled = false;

        var coordinator = Create();

        Assert.Equal(UpdateStatus.NotInstalled, coordinator.State.Status);
        Assert.Equal("0.1.0", coordinator.State.CurrentVersion);
    }

    [Fact]
    public async Task Ohne_Installer_wird_nicht_gesucht()
    {
        _client.IsInstalled = false;
        var coordinator = Create();

        var state = await coordinator.CheckAsync(CancellationToken.None);

        Assert.Equal(UpdateStatus.NotInstalled, state.Status);
        Assert.Equal(0, _client.CheckCalls);
    }

    [Fact]
    public async Task Neueres_Release_wird_als_verfuegbar_gemeldet()
    {
        _client.Available = new AvailableUpdate("0.2.0", "Neu: Auto-Update");
        var coordinator = Create();

        var state = await coordinator.CheckAsync(CancellationToken.None);

        Assert.Equal(UpdateStatus.Available, state.Status);
        Assert.Equal("0.2.0", state.AvailableVersion);
        Assert.Equal("Neu: Auto-Update", state.Notes);
        Assert.Equal(_time.GetUtcNow(), state.CheckedAt);
    }

    [Fact]
    public async Task Ohne_neueres_Release_ist_die_App_aktuell()
    {
        var coordinator = Create();

        var state = await coordinator.CheckAsync(CancellationToken.None);

        Assert.Equal(UpdateStatus.UpToDate, state.Status);
        Assert.Null(state.AvailableVersion);
    }

    [Fact]
    public async Task Netzfehler_landet_im_Zustand_und_wirft_nicht()
    {
        _client.CheckError = new HttpRequestException("offline");
        var coordinator = Create();

        var state = await coordinator.CheckAsync(CancellationToken.None);

        Assert.Equal(UpdateStatus.Error, state.Status);
        Assert.Contains("offline", state.Error);
    }

    [Fact]
    public async Task Nach_einem_Fehler_kann_erneut_gesucht_werden()
    {
        _client.CheckError = new HttpRequestException("offline");
        var coordinator = Create();
        await coordinator.CheckAsync(CancellationToken.None);
        _client.CheckError = null;

        var state = await coordinator.CheckAsync(CancellationToken.None);

        Assert.Equal(UpdateStatus.UpToDate, state.Status);
        Assert.Null(state.Error);
    }

    [Fact]
    public async Task Waehrend_der_Suche_startet_keine_zweite()
    {
        var gate = new TaskCompletionSource<AvailableUpdate?>();
        _client.CheckGate = gate.Task;
        var coordinator = Create();

        var first = coordinator.CheckAsync(CancellationToken.None);
        var second = await coordinator.CheckAsync(CancellationToken.None);
        gate.SetResult(null);
        await first;

        Assert.Equal(UpdateStatus.Checking, second.Status);
        Assert.Equal(1, _client.CheckCalls);
    }

    [Fact]
    public async Task Installieren_laedt_meldet_Fortschritt_und_startet_neu()
    {
        _client.Available = new AvailableUpdate("0.2.0", null);
        _client.ProgressSteps = [10, 60, 100];
        var coordinator = Create();
        var seen = new List<int>();
        coordinator.Changed += (_, state) =>
        {
            if (state.Status == UpdateStatus.Downloading)
            {
                seen.Add(state.Progress);
            }
        };
        await coordinator.CheckAsync(CancellationToken.None);

        var state = await coordinator.InstallAsync(CancellationToken.None);

        Assert.Equal(UpdateStatus.Ready, state.Status);
        Assert.Equal(1, _client.ApplyCalls);
        Assert.Equal("0.2.0", _client.Downloaded?.Version);
        Assert.Equal([0, 10, 60, 100], seen);
    }

    [Fact]
    public async Task Installieren_ohne_gefundenes_Update_tut_nichts()
    {
        var coordinator = Create();

        var state = await coordinator.InstallAsync(CancellationToken.None);

        Assert.Equal(UpdateStatus.Idle, state.Status);
        Assert.Equal(0, _client.ApplyCalls);
    }

    [Fact]
    public async Task Fehler_beim_Laden_wird_gemeldet_und_startet_nicht_neu()
    {
        _client.Available = new AvailableUpdate("0.2.0", null);
        _client.DownloadError = new IOException("Platte voll");
        var coordinator = Create();
        await coordinator.CheckAsync(CancellationToken.None);

        var state = await coordinator.InstallAsync(CancellationToken.None);

        Assert.Equal(UpdateStatus.Error, state.Status);
        Assert.Contains("Platte voll", state.Error);
        Assert.Equal(0, _client.ApplyCalls);
    }

    [Fact]
    public async Task Abbruch_beim_Laden_setzt_auf_verfuegbar_zurueck()
    {
        _client.Available = new AvailableUpdate("0.2.0", null);
        using var cancellation = new CancellationTokenSource();
        _client.DownloadError = new OperationCanceledException(cancellation.Token);
        var coordinator = Create();
        await coordinator.CheckAsync(CancellationToken.None);
        await cancellation.CancelAsync();

        var state = await coordinator.InstallAsync(cancellation.Token);

        Assert.Equal(UpdateStatus.Available, state.Status);
        Assert.Equal(0, state.Progress);
    }

    private sealed class FakeUpdateClient : IUpdateClient
    {
        public bool IsInstalled { get; set; } = true;

        public AvailableUpdate? Available { get; set; }

        public Exception? CheckError { get; set; }

        public Exception? DownloadError { get; set; }

        public Task<AvailableUpdate?>? CheckGate { get; set; }

        public int[] ProgressSteps { get; set; } = [];

        public int CheckCalls { get; private set; }

        public int ApplyCalls { get; private set; }

        public AvailableUpdate? Downloaded { get; private set; }

        public async Task<AvailableUpdate?> CheckAsync(CancellationToken cancellationToken)
        {
            CheckCalls++;
            if (CheckError is not null)
            {
                throw CheckError;
            }

            return CheckGate is null ? Available : await CheckGate;
        }

        public Task DownloadAsync(AvailableUpdate update, Action<int> progress, CancellationToken cancellationToken)
        {
            if (DownloadError is not null)
            {
                throw DownloadError;
            }

            foreach (var step in ProgressSteps)
            {
                progress(step);
            }

            Downloaded = update;
            return Task.CompletedTask;
        }

        public void ApplyAndRestart() => ApplyCalls++;
    }
}
