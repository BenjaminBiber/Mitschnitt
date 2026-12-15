using Mitschnitt.Core.Channels;
using Mitschnitt.Core.Pipeline;
using Mitschnitt.Core.Settings;
using Mitschnitt.Core.Storage.Repositories;

namespace Mitschnitt.Core.Scheduling;

/// <summary>
/// Zeitplan des Überblicks-Laufs (specs/002-themenkanaele/research.md › K10). Der jüngste Termin ist erledigt, sobald ein Lauf
/// ihn abdeckt; so wird ein verpasster Termin genau einmal nachgeholt und entfällt neben einem Podcast-Lauf.
/// </summary>
public sealed class OverviewSchedule(ScheduleCalculator calculator, RunRepository runs, ChannelRepository channels, TimeProvider? time = null)
{
    private const int RunsToCheck = 50;

    private readonly ScheduleCalculator _calculator = calculator ?? throw new ArgumentNullException(nameof(calculator));
    private readonly RunRepository _runs = runs ?? throw new ArgumentNullException(nameof(runs));
    private readonly ChannelRepository _channels = channels ?? throw new ArgumentNullException(nameof(channels));
    private readonly TimeProvider _time = time ?? TimeProvider.System;

    /// <summary>Nächster Termin oder null, wenn der Überblick oder Mitschnitt ausgeschaltet ist.</summary>
    public DateTimeOffset? Next(AppSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        return settings.Enabled && settings.Overview.Enabled
            ? _calculator.NextOccurrence(Schedule(settings.Overview), _time.GetUtcNow())
            : null;
    }

    /// <summary>Entscheidet, ob jetzt ein Überblicks-Lauf startet; der Podcast-Lauf muss vorher geplant sein.</summary>
    public RunRequest? Plan(AppSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        if (!settings.Enabled || !settings.Overview.Enabled || _calculator.DueOccurrence(Schedule(settings.Overview)) is not { } due)
        {
            return null;
        }

        // Vor dem allerersten Lauf gibt es nichts nachzuholen.
        var recent = _runs.ListRecent(RunsToCheck);
        if (recent.Count == 0 || recent.Any(r => Covers(r, due)))
        {
            return null;
        }

        var now = _time.GetUtcNow();
        return new RunRequest
        {
            Kind = RunKind.Overview,
            Trigger = now - due < TimeSpan.FromMinutes(2) ? RunTrigger.Scheduled : RunTrigger.CatchUp,
            ScheduledFor = due,
            CollectSince = ScheduleCalculator.CollectSince(
                _runs.GetLatestCompleted()?.FinishedAt, now, ChannelScope.MaxFreshnessDays(_channels.List(), settings)),
        };
    }

    private static bool Covers(Run run, DateTimeOffset due)
    {
        if (run.Kind == RunKind.Overview)
        {
            return run.StartedAt >= due || run.ScheduledFor >= due;
        }

        // Ein gescheiterter Podcast-Lauf hat den Überblick nicht aktualisiert.
        return run.Status is not (RunStatus.Failed or RunStatus.Blocked)
            && (run.StartedAt >= due || run.ScheduledFor >= due || run.FinishedAt is null || run.FinishedAt >= due);
    }

    private static ScheduleSettings Schedule(OverviewSettings overview) => new() { Days = overview.Days, Time = overview.Time, LeadMinutes = 0 };
}
