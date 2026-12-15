using System.Text.Json;
using Mitschnitt.Core.Channels;
using Mitschnitt.Core.Claude;
using Mitschnitt.Core.Prompts;
using Mitschnitt.Core.Settings;
using Mitschnitt.Core.Sources;
using Mitschnitt.Core.Storage.Repositories;

namespace Mitschnitt.Core.Pipeline.Steps;

/// <summary>
/// Schritt 2 <c>COLLECT_WEB</c> (contracts/pipeline-schritte.md): je aktiver X-Quelle und Reddit-Quelle ohne API-Zugang
/// ein Aufruf über <see cref="WebSearchSource"/> im Fenster <see cref="Run.CollectSince"/>. Ein fehlgeschlagener Aufruf
/// lässt die Quelle leer; für Reddit wird das ein Hinweis, für X übernimmt <see cref="CollectXApiStep"/>. Dazu je aktivem
/// Themenkanal mit Suchauftrag ein Aufruf (Element <c>channel:&lt;id&gt;</c>).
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
    private readonly ChannelScopeFactory? _scopes;
    private readonly ChannelRepository? _channels;
    private readonly InterestRepository? _interests;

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
        SourceBlockRepository? blocks = null,
        ChannelScopeFactory? scopes = null,
        ChannelRepository? channels = null,
        InterestRepository? interests = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(workingDirectory);
        _blocks = blocks;
        _scopes = scopes;
        _channels = channels;
        _interests = interests;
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
            blocklist, context, _scopes?.Create());
        var searches = _channels?.ListActive().Where(c => c.SearchEnabled).ToList() ?? [];
        if (targets.Count + searches.Count == 0)
        {
            return StepResult.Skipped("Keine Reddit- oder X-Quelle und kein Suchauftrag für die Websuche.");
        }

        Directory.CreateDirectory(_workingDirectory);
        var web = new WebSearchSource(_runner, _prompts, _settings.Load().Models.WebSearch, deniedDomains: blocklist.Domains());
        for (var index = 0; index < targets.Count; index++)
        {
            var source = targets[index];
            context.ReportItem(index + 1, targets.Count + searches.Count);
            await context.RunItemAsync(SourceItems.Key(source), ct => CollectAsync(context, web, source, ct), cancellationToken)
                .ConfigureAwait(false);
        }

        for (var index = 0; index < searches.Count; index++)
        {
            var channel = searches[index];
            context.ReportItem(targets.Count + index + 1, targets.Count + searches.Count);
            await context.RunItemAsync(SourceItems.Key(channel), ct => SearchAsync(context, web, channel, ct), cancellationToken)
                .ConfigureAwait(false);
        }

        return StepResult.Done(JsonSerializer.Serialize(new { sources = targets.Count, searches = searches.Count }));
    }

    private async Task<StepResult> SearchAsync(RunStepContext context, WebSearchSource web, Channel channel, CancellationToken cancellationToken)
    {
        var result = await web.SearchAsync(channel, _interests?.ListByChannel(channel.Id) ?? [], context.Run.CollectSince, _time.GetUtcNow(),
            context.RunId, _workingDirectory, cancellationToken).ConfigureAwait(false);
        var reason = ThrowIfUnusable(result.Outcome);
        if (result.Failed)
        {
            _channels!.RecordSearch(channel.Id, _time.GetUtcNow(), reason);
            context.AddNote($"Suchauftrag „{channel.Name}“ ausgefallen: {reason}");
            return StepResult.Failed(reason);
        }

        foreach (var finding in result.Findings)
        {
            _findings.AddIfNew(finding);
        }

        _channels!.RecordSearch(channel.Id, _time.GetUtcNow(), null);
        return StepResult.Done(SourceItems.Output(result.Findings.Count));
    }

    /// <summary>Hält den Lauf bei Abo-Limit an und blockiert ihn ohne nutzbares Claude; sonst der Grund eines Fehlschlags.</summary>
    private static string ThrowIfUnusable(ClaudeOutcome outcome)
    {
        var reason = string.IsNullOrWhiteSpace(outcome.Message) ? $"Websuche fehlgeschlagen ({outcome.Kind})." : outcome.Message;
        return outcome.Kind switch
        {
            ClaudeOutcomeKind.UsageLimit =>
                throw new RunPauseException(RunPauseReason.UsageLimit, "Nutzungslimit des Claude-Abos erreicht – der Lauf wird automatisch fortgesetzt."),
            ClaudeOutcomeKind.Auth or ClaudeOutcomeKind.NotInstalled => throw new RunBlockedException(reason, outcome.Kind == ClaudeOutcomeKind.Auth),
            _ => reason,
        };
    }

    private async Task<StepResult> CollectAsync(RunStepContext context, WebSearchSource web, Source source, CancellationToken cancellationToken)
    {
        var result = await web.CollectAsync(source, context.Run.CollectSince, _time.GetUtcNow(), context.RunId, _workingDirectory, cancellationToken)
            .ConfigureAwait(false);
        var reason = ThrowIfUnusable(result.Outcome);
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
