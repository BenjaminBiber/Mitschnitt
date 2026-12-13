using Mitschnitt.Core.Episodes;
using Mitschnitt.Core.Settings;
using Mitschnitt.Core.Storage.Repositories;
using Mitschnitt.Core.Usage;

namespace Mitschnitt.Core.Pipeline;

/// <summary>
/// Stellt <see cref="AppStatus"/> zusammen: Hauptschalter und Ersteinrichtung aus den Einstellungen, aktiver Lauf aus dem
/// <see cref="ProgressReporter"/> bzw. der Datenbank, letzter Lauf und neueste Folge. Den nächsten Termin liefert
/// <paramref name="nextRun"/>, sobald es einen Zeitplan gibt.
/// </summary>
public sealed class AppStatusService(
    SettingsStore settings,
    RunRepository runs,
    EpisodeRepository episodes,
    EpisodeArchive archive,
    ProgressReporter progress,
    Func<AppSettings, DateTimeOffset?>? nextRun = null,
    Func<AppSettings, MonthUsageInfo?>? usage = null,
    TipRepository? tips = null)
{
    private readonly Func<AppSettings, MonthUsageInfo?> _usage = usage ?? (_ => null);
    private readonly SettingsStore _settings = settings ?? throw new ArgumentNullException(nameof(settings));
    private readonly RunRepository _runs = runs ?? throw new ArgumentNullException(nameof(runs));
    private readonly EpisodeRepository _episodes = episodes ?? throw new ArgumentNullException(nameof(episodes));
    private readonly EpisodeArchive _archive = archive ?? throw new ArgumentNullException(nameof(archive));
    private readonly ProgressReporter _progress = progress ?? throw new ArgumentNullException(nameof(progress));
    private readonly Func<AppSettings, DateTimeOffset?> _nextRun = nextRun ?? (_ => null);

    /// <summary>Aktueller Stand.</summary>
    /// <exception cref="InvalidDataException">Einstellungen und Sicherungskopie sind unlesbar.</exception>
    public AppStatus Get()
    {
        var current = _settings.Load();
        var latest = _runs.GetLatest();
        return new AppStatus
        {
            Enabled = current.Enabled,
            OnboardingCompleted = current.OnboardingCompleted,
            NextRunAt = current.Enabled ? _nextRun(current) : null,
            ActiveRun = ActiveRun(),
            LastRun = latest is null ? null : new LastRunInfo
            {
                Id = latest.Id,
                Status = DbValue.FromEnum(latest.Status),
                StartedAt = latest.StartedAt,
                FinishedAt = latest.FinishedAt,
                Message = RunNotes.Read(latest.Notes).LastOrDefault(),
                EpisodeId = _episodes.GetByRun(latest.Id)?.Id,
            },
            LatestEpisode = _archive.Latest(),
            Usage = _usage(current),
            OpenTips = tips?.ListOpen().Count ?? 0,
        };
    }

    private RunProgressPayload? ActiveRun()
    {
        var active = _runs.GetActive();
        if (active is null)
        {
            return null;
        }

        var reported = _progress.Current;
        if (reported is not null && reported.RunId == active.Id && !reported.IsFinished)
        {
            return RunProgressPayload.From(reported);
        }

        return new RunProgressPayload { RunId = active.Id, Status = DbValue.FromEnum(active.Status) };
    }
}
