using System.Globalization;
using System.Text.Json;
using Mitschnitt.Core.Abstractions;
using Mitschnitt.Core.Delivery;
using Mitschnitt.Core.Episodes;
using Mitschnitt.Core.Settings;
using Mitschnitt.Core.Storage.Repositories;

namespace Mitschnitt.Core.Pipeline.Steps;

/// <summary>
/// Schritt 11 <c>FINALIZE</c> (contracts/pipeline-schritte.md): markiert die Kandidaten der Folge als <c>COVERED</c> und ihre
/// Tipps als <c>TAKEN</c>, kopiert die MP3 mit <see cref="EpisodeExporter"/> in den Ausgabeordner, stellt sie über
/// <see cref="IEpisodeDelivery"/> zu (Telegram) und meldet die Folge per Benachrichtigung. Ein fehlgeschlagener Export oder
/// eine fehlgeschlagene Zustellung wird zum Hinweis, der Lauf endet dann mit <c>PARTIAL</c>; den Lauf-Status
/// setzt der <see cref="RunOrchestrator"/>. Bei Flaute wird die Folge zum Flaute-Eintrag ohne Audio. Limit-Warnungen meldet
/// <see cref="Usage.UsageLedger"/> schon beim Buchen.
/// </summary>
public sealed class FinalizeStep : IRunStep
{
    /// <summary>Überschrift der Benachrichtigung bei Flaute und Text des Flaute-Eintrags.</summary>
    public const string NothingMessage = SelectStep.NothingTitle;

    private readonly SettingsStore _settings;
    private readonly EpisodeRepository _episodes;
    private readonly EpisodeTopicRepository _episodeTopics;
    private readonly CandidateRepository _candidates;
    private readonly FindingRepository _findings;
    private readonly TipRepository _tips;
    private readonly INotifier _notifier;
    private readonly string _mediaFolder;
    private readonly TimeProvider _time;
    private readonly IReadOnlyList<IEpisodeDelivery> _deliveries;

    /// <summary>
    /// Erstellt den Schritt; das Datum im Dateinamen ist der Erstellungstag der Folge in der Zeitzone von <paramref name="time"/>.
    /// <paramref name="deliveries"/> stellen die Folge zusätzlich zu, auch die Flaute.
    /// </summary>
    public FinalizeStep(
        SettingsStore settings,
        EpisodeRepository episodes,
        EpisodeTopicRepository episodeTopics,
        CandidateRepository candidates,
        FindingRepository findings,
        TipRepository tips,
        INotifier notifier,
        string mediaFolder,
        TimeProvider? time = null,
        IEnumerable<IEpisodeDelivery>? deliveries = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(mediaFolder);
        _settings = settings ?? throw new ArgumentNullException(nameof(settings));
        _episodes = episodes ?? throw new ArgumentNullException(nameof(episodes));
        _episodeTopics = episodeTopics ?? throw new ArgumentNullException(nameof(episodeTopics));
        _candidates = candidates ?? throw new ArgumentNullException(nameof(candidates));
        _findings = findings ?? throw new ArgumentNullException(nameof(findings));
        _tips = tips ?? throw new ArgumentNullException(nameof(tips));
        _notifier = notifier ?? throw new ArgumentNullException(nameof(notifier));
        _mediaFolder = mediaFolder;
        _time = time ?? TimeProvider.System;
        _deliveries = deliveries?.ToList() ?? [];
    }

    /// <inheritdoc />
    public string Name => PipelineSteps.Finalize;

    /// <summary>Dauer als <c>m:ss</c>.</summary>
    public static string FormatDuration(int seconds) =>
        $"{(seconds / 60).ToString(CultureInfo.InvariantCulture)}:{(seconds % 60).ToString("00", CultureInfo.InvariantCulture)}";

    /// <summary>Route der Folge in der Oberfläche.</summary>
    public static string Route(long episodeId) => $"/episodes/{episodeId.ToString(CultureInfo.InvariantCulture)}";

    /// <inheritdoc />
    public async Task<StepResult> ExecuteAsync(RunStepContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);

        var episode = _episodes.GetByRun(context.RunId);
        var topics = episode is null ? [] : _episodeTopics.ListByEpisode(episode.Id);
        if (episode is null || episode.Kind == EpisodeKind.Nothing || topics.Count == 0)
        {
            if (episode is not null && episode.Kind != EpisodeKind.Nothing)
            {
                _episodes.SetKind(episode.Id, EpisodeKind.Nothing, SelectStep.NothingTitle);
            }

            if (episode is not null)
            {
                await DeliverAsync(context, episode.Id, cancellationToken).ConfigureAwait(false);
            }

            _notifier.Show(new Notification("Flaute", NothingMessage, episode is null ? null : Route(episode.Id)));
            return StepResult.Done(JsonSerializer.Serialize(new { episodeId = episode?.Id, kind = "NOTHING" }));
        }

        foreach (var candidateId in topics.Select(t => t.CandidateId).OfType<long>().Distinct())
        {
            _candidates.SetStatus(candidateId, CandidateStatus.Covered);
            foreach (var finding in _findings.ListByCandidate(candidateId))
            {
                if (MergeStep.TryParseTipExternalId(finding.ExternalId, out var tipId))
                {
                    _tips.MarkTaken(tipId, episode.Id);
                }
            }
        }

        var exported = Export(context, episode);
        await DeliverAsync(context, episode.Id, cancellationToken).ConfigureAwait(false);
        _notifier.Show(Notify(episode, context.Notes));
        return StepResult.Done(JsonSerializer.Serialize(new
        {
            episodeId = episode.Id,
            covered = topics.Count,
            exportPath = exported,
        }));
    }

    private async Task DeliverAsync(RunStepContext context, long episodeId, CancellationToken cancellationToken)
    {
        foreach (var delivery in _deliveries)
        {
            if (await delivery.DeliverAsync(episodeId, cancellationToken).ConfigureAwait(false) is { } note)
            {
                context.AddNote(note);
            }
        }
    }

    private string? Export(RunStepContext context, Episode episode)
    {
        if (episode.ExportStatus == ExportStatus.Exported)
        {
            // Fortsetzung nach einem Abbruch: die Kopie liegt schon im Ausgabeordner.
            return episode.ExportPath;
        }

        var outputFolder = _settings.Load().OutputFolder;
        var source = MediaUrl.FullPath(_mediaFolder, episode.AudioFile);
        if (string.IsNullOrWhiteSpace(outputFolder) || source is null)
        {
            return null;
        }

        try
        {
            var date = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(episode.CreatedAt, _time.LocalTimeZone).DateTime);
            var path = EpisodeExporter.Export(source, outputFolder, date, episode.Title);
            _episodes.SetExport(episode.Id, path, ExportStatus.Exported, episode.Notes);
            return path;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            var note = $"Kopie in den Ausgabeordner fehlgeschlagen: {ex.Message}";
            _episodes.SetExport(episode.Id, null, ExportStatus.Failed, note);
            context.AddNote(note);
            return null;
        }
    }

    private static Notification Notify(Episode episode, IReadOnlyList<string> notes)
    {
        var length = episode.DurationSeconds is { } seconds && episode.AudioFile is not null ? FormatDuration(seconds) : "nur Text";
        var message = $"Neue Folge: {episode.Title} ({length})";
        if (notes.Count == 0)
        {
            return new Notification("Neue Folge", message, Route(episode.Id));
        }

        var hints = notes.Count == 1 ? "1 Hinweis" : $"{notes.Count.ToString(CultureInfo.InvariantCulture)} Hinweise";
        return new Notification("Folge fertig", $"{message} – {hints}: {notes[0]}", Route(episode.Id));
    }
}
