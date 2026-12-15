using Mitschnitt.Core.Pipeline.Steps;
using Mitschnitt.Core.Storage.Repositories;

namespace Mitschnitt.Core.Pipeline;

/// <summary>
/// Liest einen Lauf mit Schritten, Hinweisen, Claude-Verbrauch und Folge für <c>runs.get</c>. Elemente <c>source:&lt;id&gt;</c>
/// der Sammelschritte tragen ihre Quelle mit, damit die Oberfläche Anbieter und Namen statt der Kennung zeigt.
/// </summary>
public sealed class RunDetails(
    RunRepository runs, RunStepRepository steps, ClaudeCallRepository calls, EpisodeRepository episodes, SourceRepository? sources = null,
    ChannelRepository? channels = null)
{
    private readonly RunRepository _runs = runs ?? throw new ArgumentNullException(nameof(runs));
    private readonly RunStepRepository _steps = steps ?? throw new ArgumentNullException(nameof(steps));
    private readonly ClaudeCallRepository _calls = calls ?? throw new ArgumentNullException(nameof(calls));
    private readonly EpisodeRepository _episodes = episodes ?? throw new ArgumentNullException(nameof(episodes));

    /// <summary>Lauf oder null.</summary>
    public RunDetail? Get(long runId)
    {
        var run = _runs.Get(runId);
        if (run is null)
        {
            return null;
        }

        var stepRecords = _steps.ListByRun(runId);
        var sourcesById = stepRecords.Any(s => SourceItems.ParseKey(s.ItemKey) is not null) && sources is not null
            ? sources.List().ToDictionary(s => s.Id)
            : [];

        var channelNames = channels?.List().ToDictionary(c => SourceItems.Key(c), c => c.Name, StringComparer.Ordinal) ?? [];

        return new RunDetail
        {
            Id = run.Id,
            Kind = DbValue.FromEnum(run.Kind),
            Trigger = DbValue.FromEnum(run.Trigger),
            Status = DbValue.FromEnum(run.Status),
            ScheduledFor = run.ScheduledFor,
            StartedAt = run.StartedAt,
            FinishedAt = run.FinishedAt,
            ClaudeProfile = run.ClaudeProfile,
            Notes = RunNotes.Read(run.Notes),
            Steps = [.. stepRecords.Select(s => new RunStepView
            {
                Step = s.Step,
                ItemKey = s.ItemKey,
                Source = SourceItems.ParseKey(s.ItemKey) is { } id && sourcesById.TryGetValue(id, out var source)
                    ? new RunStepSource { Id = source.Id, Type = DbValue.FromEnum(source.Type), Value = source.Value, Label = source.Label }
                    : null,
                Channel = channelNames.GetValueOrDefault(s.ItemKey),
                Status = DbValue.FromEnum(s.Status),
                Error = s.Error,
                Detail = SpeechChunkDetail.Describe(s.Step, s.ItemKey, s.Output),
                Attempts = s.Attempts,
                StartedAt = s.StartedAt,
                FinishedAt = s.FinishedAt,
            })],
            Usage = RunStepUsage.Summarize(_calls.ListByRun(runId)),
            EpisodeId = _episodes.GetByRun(runId)?.Id,
        };
    }
}
