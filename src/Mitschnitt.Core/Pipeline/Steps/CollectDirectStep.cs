using System.Text.Json;
using Mitschnitt.Core.Channels;
using Mitschnitt.Core.Sources;
using Mitschnitt.Core.Storage.Repositories;

namespace Mitschnitt.Core.Pipeline.Steps;

/// <summary>
/// Schritt 1 <c>COLLECT_DIRECT</c> (contracts/pipeline-schritte.md): fragt jede aktive Quelle mit direktem Zugang
/// (Hacker News, GitHub, YouTube, Feed, Seitenbeobachtung, Reddit mit API-Zugang) als eigenes Element ab.
/// Eine ausgefallene Quelle wird Hinweis des Laufs; der Schritt läuft weiter.
/// </summary>
public sealed class CollectDirectStep : IRunStep
{
    private readonly SourceRepository _sources;
    private readonly FindingRepository _findings;
    private readonly Dictionary<SourceType, ISource> _fetchers;
    private readonly RedditApiSource? _reddit;
    private readonly TimeProvider _time;
    private readonly SourceBlockRepository? _blocks;
    private readonly ChannelScopeFactory? _scopes;

    /// <summary>
    /// Erstellt den Schritt; <paramref name="reddit"/> wird nur genutzt, wenn Zugangsdaten hinterlegt sind. Quellen, die
    /// <paramref name="blocks"/> sperrt oder die laut <paramref name="scopes"/> keinem aktiven Kanal dienen, werden nicht abgefragt.
    /// </summary>
    public CollectDirectStep(
        SourceRepository sources, FindingRepository findings, IEnumerable<ISource> fetchers, RedditApiSource? reddit = null, TimeProvider? time = null,
        SourceBlockRepository? blocks = null, ChannelScopeFactory? scopes = null)
    {
        _blocks = blocks;
        _scopes = scopes;
        ArgumentNullException.ThrowIfNull(fetchers);
        _sources = sources ?? throw new ArgumentNullException(nameof(sources));
        _findings = findings ?? throw new ArgumentNullException(nameof(findings));
        _fetchers = [];
        foreach (var fetcher in fetchers)
        {
            foreach (var type in fetcher.Types)
            {
                _fetchers[type] = fetcher;
            }
        }

        _reddit = reddit;
        _time = time ?? TimeProvider.System;
    }

    /// <inheritdoc />
    public string Name => PipelineSteps.CollectDirect;

    /// <inheritdoc />
    public bool AppliesTo(RunKind kind) => true;

    /// <inheritdoc />
    public async Task<StepResult> ExecuteAsync(RunStepContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        var redditApi = _reddit is { IsConfigured: true } ? _reddit : null;
        var targets = SourceItems.WithoutBlocked(
            _sources.ListEnabled().Where(s => _fetchers.ContainsKey(s.Type) || (s.Type == SourceType.Reddit && redditApi is not null)),
            SourceBlocklist.Load(_blocks), context, _scopes?.Create());

        for (var index = 0; index < targets.Count; index++)
        {
            var source = targets[index];
            context.ReportItem(index + 1, targets.Count);
            await context.RunItemAsync(SourceItems.Key(source), ct => FetchAsync(context, source, redditApi, ct), cancellationToken)
                .ConfigureAwait(false);
        }

        return StepResult.Done(JsonSerializer.Serialize(new { sources = targets.Count }));
    }

    private async Task<StepResult> FetchAsync(RunStepContext context, Source source, RedditApiSource? redditApi, CancellationToken cancellationToken)
    {
        try
        {
            if (source.Type == SourceType.Reddit)
            {
                var api = await redditApi!.FetchAsync(source, cancellationToken).ConfigureAwait(false);
                if (api.Notice is not null && api.Findings.Count == 0)
                {
                    return SourceItems.Fail(context, _sources, source, api.Notice, _time.GetUtcNow());
                }

                return SourceItems.Store(_sources, _findings, source, api.Findings, api.Cursor, _time.GetUtcNow());
            }

            var result = await _fetchers[source.Type].FetchAsync(source, cancellationToken).ConfigureAwait(false);
            return SourceItems.Store(_sources, _findings, source, result.Findings, result.Cursor, _time.GetUtcNow());
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            return SourceItems.Fail(context, _sources, source, ex.Message, _time.GetUtcNow());
        }
    }
}
