using System.Threading.Channels;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Mitschnitt.Core.Abstractions;
using Mitschnitt.Core.Channels;
using Mitschnitt.Core.Scheduling;
using Mitschnitt.Core.Settings;
using Mitschnitt.Core.Storage.Repositories;
using Channel = System.Threading.Channels.Channel;

namespace Mitschnitt.Host.Hosting;

/// <summary>
/// Prüft minütlich und nach Ruhezustand bzw. Anmeldung (<see cref="IPowerEvents.Resumed"/>), ob ein geplanter Lauf fällig ist:
/// zuerst der Podcast-Lauf, nur ohne ihn der Überblicks-Lauf. Läuft schon einer, plant die nächste Prüfung neu
/// (research R11). Die erste Prüfung nach dem Start holt höchstens den jüngsten verpassten Termin nach (FR-034).
/// Die Stromquelle spielt keine Rolle.
/// </summary>
public sealed class SchedulerHostedService : BackgroundService
{
    private static readonly TimeSpan _checkInterval = TimeSpan.FromMinutes(1);

    private readonly PipelineHostedService _pipeline;
    private readonly SettingsStore _settings;
    private readonly RunRepository _runs;
    private readonly ScheduleCalculator _calculator;
    private readonly OverviewSchedule _overview;
    private readonly ChannelRepository _channels;
    private readonly INetworkStatus _network;
    private readonly IPowerEvents _power;
    private readonly TimeProvider _time;
    private readonly ILogger<SchedulerHostedService> _logger;
    private readonly Channel<bool> _wakeups = Channel.CreateBounded<bool>(new BoundedChannelOptions(1)
    {
        FullMode = BoundedChannelFullMode.DropWrite,
        SingleReader = true,
    });

    public SchedulerHostedService(
        PipelineHostedService pipeline,
        SettingsStore settings,
        RunRepository runs,
        ScheduleCalculator calculator,
        OverviewSchedule overview,
        ChannelRepository channels,
        INetworkStatus network,
        IPowerEvents power,
        TimeProvider time,
        ILogger<SchedulerHostedService> logger)
    {
        _pipeline = pipeline;
        _settings = settings;
        _runs = runs;
        _calculator = calculator;
        _overview = overview;
        _channels = channels;
        _network = network;
        _power = power;
        _time = time;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _power.Resumed += OnResumed;
        try
        {
            await _pipeline.Ready.WaitAsync(stoppingToken).ConfigureAwait(false);
            using var timer = new PeriodicTimer(_checkInterval, _time);
            var tick = timer.WaitForNextTickAsync(stoppingToken).AsTask();
            Check();

            while (!stoppingToken.IsCancellationRequested)
            {
                var wakeup = _wakeups.Reader.WaitToReadAsync(stoppingToken).AsTask();
                var finished = await Task.WhenAny(wakeup, tick).ConfigureAwait(false);
                await finished.ConfigureAwait(false);
                if (finished == tick)
                {
                    tick = timer.WaitForNextTickAsync(stoppingToken).AsTask();
                }

                while (_wakeups.Reader.TryRead(out _))
                {
                }

                Check();
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
        }
        finally
        {
            _power.Resumed -= OnResumed;
        }
    }

    private void OnResumed(object? sender, EventArgs e) => _wakeups.Writer.TryWrite(true);

    private void Check()
    {
        if (_pipeline.IsBusy)
        {
            return;
        }

        try
        {
            var settings = _settings.Load();
            var window = settings with { FreshnessDays = ChannelScope.MaxFreshnessDays(_channels.List(), settings) };
            var request = _calculator.Plan(window, _runs.GetLatestScheduledFor(), _runs.GetLatest(RunKind.Podcast)?.FinishedAt);
            // Überblicks-Läufe warten nicht auf das Netz: Ohne Verbindung bleibt der Termin offen.
            if (request is null && _network.IsAvailable)
            {
                request = _overview.Plan(settings);
            }

            if (request is not null && _pipeline.TryStart(request))
            {
                _logger.LogInformation("Lauf ({Kind}) für den Termin {ScheduledFor} gestartet ({Trigger}).",
                    request.Kind, request.ScheduledFor, request.Trigger);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Zeitplan konnte nicht geprüft werden.");
        }
    }
}
