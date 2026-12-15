using System.Text.Json;
using Mitschnitt.Core.Abstractions;
using Mitschnitt.Core.Channels;
using Mitschnitt.Core.Settings;
using Mitschnitt.Core.Sources;
using Mitschnitt.Core.Storage.Repositories;
using Mitschnitt.Core.Usage;

namespace Mitschnitt.Core.Pipeline.Steps;

/// <summary>
/// Schritt 3 <c>COLLECT_X_API</c> (contracts/pipeline-schritte.md, research.md › R6): fragt genau die X-Quellen über die
/// X-API ab, für die <see cref="CollectWebStep"/> keinen Treffer geliefert hat. Limit oder HTTP 402 überspringen die Quelle
/// mit Hinweis. Ohne X-API-Zugang wird eine X-Quelle, deren Websuche fehlgeschlagen ist, als ausgefallen gemeldet.
/// </summary>
public sealed class CollectXApiStep : IRunStep
{
    /// <summary>Grund, wenn keine X-Quelle den Ersatz braucht.</summary>
    public const string NothingToDo = "Alle X-Quellen haben über die Websuche Treffer geliefert.";

    /// <summary>Grund ohne hinterlegten X-API-Zugang.</summary>
    public const string NotConfigured = "X-API nicht eingerichtet.";

    private readonly SettingsStore _settings;
    private readonly SourceRepository _sources;
    private readonly FindingRepository _findings;
    private readonly HttpClient _http;
    private readonly ISecretStore _secrets;
    private readonly UsageLedger _ledger;
    private readonly TimeProvider _time;
    private readonly SourceBlockRepository? _blocks;
    private readonly ChannelScopeFactory? _scopes;

    /// <summary>Erstellt den Schritt (gesperrte Quellen aus <paramref name="blocks"/> werden übersprungen); je Ausführung entsteht eine <see cref="XApiSource"/> mit den Grenzen aus den Einstellungen.</summary>
    public CollectXApiStep(
        SettingsStore settings,
        SourceRepository sources,
        FindingRepository findings,
        HttpClient http,
        ISecretStore secrets,
        UsageLedger ledger,
        TimeProvider? time = null,
        SourceBlockRepository? blocks = null,
        ChannelScopeFactory? scopes = null)
    {
        _blocks = blocks;
        _scopes = scopes;
        _settings = settings ?? throw new ArgumentNullException(nameof(settings));
        _sources = sources ?? throw new ArgumentNullException(nameof(sources));
        _findings = findings ?? throw new ArgumentNullException(nameof(findings));
        _http = http ?? throw new ArgumentNullException(nameof(http));
        _secrets = secrets ?? throw new ArgumentNullException(nameof(secrets));
        _ledger = ledger ?? throw new ArgumentNullException(nameof(ledger));
        _time = time ?? TimeProvider.System;
    }

    /// <inheritdoc />
    public string Name => PipelineSteps.CollectXApi;

    /// <inheritdoc />
    public async Task<StepResult> ExecuteAsync(RunStepContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        var targets = SourceItems.WithoutBlocked(
                _sources.ListEnabled().Where(s => s.Type is SourceType.XAccount or SourceType.XSearch), SourceBlocklist.Load(_blocks), context,
                _scopes?.Create())
            .Select(s => (Source: s, WebFound: SourceItems.Found(context.GetOutput(PipelineSteps.CollectWeb, SourceItems.Key(s)))))
            .Where(t => t.WebFound is null or 0)
            .ToList();
        if (targets.Count == 0)
        {
            return StepResult.Skipped(NothingToDo);
        }

        var api = new XApiSource(_http, _secrets, _ledger, _settings.Load().XApi, _time, context.RunId);
        if (!api.IsConfigured)
        {
            foreach (var (source, _) in targets.Where(t => t.WebFound is null))
            {
                context.AddNote(SourceItems.FailureNote(source, $"Websuche fehlgeschlagen, {NotConfigured}"));
            }

            return StepResult.Skipped(NotConfigured);
        }

        for (var index = 0; index < targets.Count; index++)
        {
            var source = targets[index].Source;
            context.ReportItem(index + 1, targets.Count);
            await context.RunItemAsync(SourceItems.Key(source), ct => FetchAsync(context, api, source, ct), cancellationToken)
                .ConfigureAwait(false);
        }

        return StepResult.Done(JsonSerializer.Serialize(new { sources = targets.Count }));
    }

    private async Task<StepResult> FetchAsync(RunStepContext context, XApiSource api, Source source, CancellationToken cancellationToken)
    {
        try
        {
            var result = await api.FetchAsync(source, cancellationToken).ConfigureAwait(false);
            var stored = SourceItems.Store(_sources, _findings, source, result.Findings, result.Cursor, _time.GetUtcNow());
            if (result.Notice is null)
            {
                return stored;
            }

            context.AddNote($"Quelle „{SourceItems.Label(source)}“: {result.Notice}");
            return result.Findings.Count == 0 ? StepResult.Skipped(result.Notice) : stored;
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            return SourceItems.Fail(context, _sources, source, ex.Message, _time.GetUtcNow());
        }
    }
}
