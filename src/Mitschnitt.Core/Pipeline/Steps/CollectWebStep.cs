using System.Text.Json;
using Mitschnitt.Core.Claude;
using Mitschnitt.Core.Prompts;
using Mitschnitt.Core.Settings;
using Mitschnitt.Core.Sources;
using Mitschnitt.Core.Storage.Repositories;

namespace Mitschnitt.Core.Pipeline.Steps;

/// <summary>
/// Schritt 2 <c>COLLECT_WEB</c> (contracts/pipeline-schritte.md): je aktiver X-Quelle und Reddit-Quelle ohne API-Zugang
/// ein Aufruf über <see cref="WebSearchSource"/> im Fenster <see cref="Run.CollectSince"/>. Ein fehlgeschlagener Aufruf
/// lässt die Quelle leer; für Reddit wird das ein Hinweis, für X übernimmt <see cref="CollectXApiStep"/>.
/// Abo-Limit hält den Lauf an, ein nicht nutzbares Claude blockiert ihn.
/// </summary>
public sealed class CollectWebStep : IRunStep
{
    private readonly SettingsStore _settings;
    private readonly SourceRepository _sources;
    private readonly FindingRepository _findings;
    private readonly IClaudeRunner _runner;
    private readonly PromptLibrary _prompts;
    private readonly string _workingDirectory;
    private readonly RedditApiSource? _reddit;
    private readonly TimeProvider _time;
    private readonly SourceBlockRepository? _blocks;

    /// <summary>
    /// Erstellt den Schritt; <paramref name="workingDirectory"/> ist der leere Arbeitsordner der Aufrufe. Gesperrte Quellen
    /// aus <paramref name="blocks"/> werden übersprungen, gesperrte Domains darf die Websuche nicht abrufen.
    /// </summary>
    public CollectWebStep(
        SettingsStore settings,
        SourceRepository sources,
        FindingRepository findings,
        IClaudeRunner runner,
        PromptLibrary prompts,
        string workingDirectory,
        RedditApiSource? reddit = null,
        TimeProvider? time = null,
        SourceBlockRepository? blocks = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(workingDirectory);
        _blocks = blocks;
        _settings = settings ?? throw new ArgumentNullException(nameof(settings));
        _sources = sources ?? throw new ArgumentNullException(nameof(sources));
        _findings = findings ?? throw new ArgumentNullException(nameof(findings));
        _runner = runner ?? throw new ArgumentNullException(nameof(runner));
        _prompts = prompts ?? throw new ArgumentNullException(nameof(prompts));
        _workingDirectory = workingDirectory;
        _reddit = reddit;
        _time = time ?? TimeProvider.System;
    }

    /// <inheritdoc />
    public string Name => PipelineSteps.CollectWeb;

    /// <inheritdoc />
    public async Task<StepResult> ExecuteAsync(RunStepContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        var redditViaApi = _reddit is { IsConfigured: true };
        var blocklist = SourceBlocklist.Load(_blocks);
        var targets = SourceItems.WithoutBlocked(
            _sources.ListEnabled().Where(s => WebSearchSource.Supports(s.Type) && !(s.Type == SourceType.Reddit && redditViaApi)),
            blocklist, context);
        if (targets.Count == 0)
        {
            return StepResult.Skipped("Keine Reddit- oder X-Quelle für die Websuche.");
        }

        Directory.CreateDirectory(_workingDirectory);
        var web = new WebSearchSource(_runner, _prompts, _settings.Load().Models.WebSearch, deniedDomains: blocklist.Domains());
        for (var index = 0; index < targets.Count; index++)
        {
            var source = targets[index];
            context.ReportItem(index + 1, targets.Count);
            await context.RunItemAsync(SourceItems.Key(source), ct => CollectAsync(context, web, source, ct), cancellationToken)
                .ConfigureAwait(false);
        }

        return StepResult.Done(JsonSerializer.Serialize(new { sources = targets.Count }));
    }

    private async Task<StepResult> CollectAsync(RunStepContext context, WebSearchSource web, Source source, CancellationToken cancellationToken)
    {
        var result = await web.CollectAsync(source, context.Run.CollectSince, _time.GetUtcNow(), context.RunId, _workingDirectory, cancellationToken)
            .ConfigureAwait(false);
        var outcome = result.Outcome;
        var reason = string.IsNullOrWhiteSpace(outcome.Message) ? $"Websuche fehlgeschlagen ({outcome.Kind})." : outcome.Message;
        switch (outcome.Kind)
        {
            case ClaudeOutcomeKind.UsageLimit:
                throw new RunPauseException(RunPauseReason.UsageLimit, "Nutzungslimit des Claude-Abos erreicht – der Lauf wird automatisch fortgesetzt.");
            case ClaudeOutcomeKind.Auth or ClaudeOutcomeKind.NotInstalled:
                throw new RunBlockedException(reason, outcome.Kind == ClaudeOutcomeKind.Auth);
        }

        if (!result.Failed)
        {
            return SourceItems.Store(_sources, _findings, source, result.Findings, source.Cursor, _time.GetUtcNow());
        }

        if (source.Type == SourceType.Reddit)
        {
            return SourceItems.Fail(context, _sources, source, reason, _time.GetUtcNow());
        }

        // X-Quellen gelten als leer; ob sie ausgefallen sind, entscheidet erst der X-API-Ersatz.
        _sources.RecordFetch(source.Id, source.Cursor, _time.GetUtcNow(), reason);
        return StepResult.Failed(reason);
    }
}
