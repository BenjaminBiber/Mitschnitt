using NewsPlug.Core.Storage.Repositories;

namespace NewsPlug.Core.Pipeline;

/// <summary>Liest einen Lauf mit Schritten, Hinweisen, Claude-Verbrauch und Folge für <c>runs.get</c>.</summary>
public sealed class RunDetails(RunRepository runs, RunStepRepository steps, ClaudeCallRepository calls, EpisodeRepository episodes)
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

        var usage = _calls.ListByRun(runId)
            .GroupBy(c => c.Step, StringComparer.Ordinal)
            .OrderBy(g => Position(g.Key))
            .Select(g => new RunStepUsage
            {
                Step = g.Key,
                Calls = g.Count(),
                InputTokens = g.Sum(c => c.InputTokens),
                OutputTokens = g.Sum(c => c.OutputTokens),
                WebSearches = g.Sum(c => c.WebSearches),
                ReportedCostUsd = g.Any(c => c.ReportedCostUsd is not null) ? g.Sum(c => c.ReportedCostUsd ?? 0) : null,
                DurationMs = g.Sum(c => c.DurationMs),
            })
            .ToList();

        return new RunDetail
        {
            Id = run.Id,
            Trigger = DbValue.FromEnum(run.Trigger),
            Status = DbValue.FromEnum(run.Status),
            ScheduledFor = run.ScheduledFor,
            StartedAt = run.StartedAt,
            FinishedAt = run.FinishedAt,
            ClaudeProfile = run.ClaudeProfile,
            Notes = RunNotes.Read(run.Notes),
            Steps = [.. _steps.ListByRun(runId).Select(s => new RunStepView
            {
                Step = s.Step,
                ItemKey = s.ItemKey,
                Status = DbValue.FromEnum(s.Status),
                Error = s.Error,
                Attempts = s.Attempts,
                StartedAt = s.StartedAt,
                FinishedAt = s.FinishedAt,
            })],
            Usage = usage,
            EpisodeId = _episodes.GetByRun(runId)?.Id,
        };
    }

    private static int Position(string step)
    {
        var index = PipelineSteps.Order.ToList().IndexOf(step);
        return index < 0 ? int.MaxValue : index;
    }
}
