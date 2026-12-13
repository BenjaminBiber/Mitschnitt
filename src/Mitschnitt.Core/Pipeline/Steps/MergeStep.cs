using System.Text.Json;
using Mitschnitt.Core.Selection;
using Mitschnitt.Core.Storage.Repositories;

namespace Mitschnitt.Core.Pipeline.Steps;

/// <summary>
/// Schritt 4 <c>MERGE</c> (contracts/pipeline-schritte.md): übernimmt offene Tipps als Fundstücke (<see cref="FetchPath.Tip"/>)
/// und führt alle noch nicht zugeordneten Fundstücke seit <see cref="Run.CollectSince"/> über <see cref="CandidateMerger"/>
/// zu Kandidaten zusammen. Hat keine aktive Quelle etwas geliefert und gibt es keinen offenen Tipp, scheitert der Lauf.
/// Ergebnis: <c>{"candidates":[…],"tips":n}</c> mit den berührten Kandidaten.
/// </summary>
public sealed class MergeStep(
    SourceRepository sources, FindingRepository findings, CandidateRepository candidates, TipRepository tips, TimeProvider? time = null) : IRunStep
{
    /// <summary>Ursache, wenn alle aktiven Quellen ausgefallen sind und kein Tipp offen ist.</summary>
    public const string AllSourcesFailed = "Alle Quellen sind ausgefallen und es gibt keine offenen Tipps.";

    /// <summary>Ursache, wenn keine Quelle eingeschaltet und kein Tipp offen ist.</summary>
    public const string NoSources = "Keine Quelle ist eingeschaltet und es gibt keine offenen Tipps.";

    private static readonly string[] CollectSteps = [PipelineSteps.CollectDirect, PipelineSteps.CollectWeb, PipelineSteps.CollectXApi];

    private readonly SourceRepository _sources = sources ?? throw new ArgumentNullException(nameof(sources));
    private readonly FindingRepository _findings = findings ?? throw new ArgumentNullException(nameof(findings));
    private readonly CandidateRepository _candidates = candidates ?? throw new ArgumentNullException(nameof(candidates));
    private readonly TipRepository _tips = tips ?? throw new ArgumentNullException(nameof(tips));
    private readonly TimeProvider _time = time ?? TimeProvider.System;

    /// <inheritdoc />
    public string Name => PipelineSteps.Merge;

    /// <summary><c>external_id</c> des Fundstücks zu einem Tipp.</summary>
    public static string TipExternalId(long tipId) => $"tip:{tipId}";

    /// <summary>Liest die Tipp-ID aus einer <c>external_id</c> der Form <c>tip:&lt;id&gt;</c>.</summary>
    public static bool TryParseTipExternalId(string externalId, out long tipId)
    {
        tipId = 0;
        return externalId is not null
            && externalId.StartsWith("tip:", StringComparison.Ordinal)
            && long.TryParse(externalId["tip:".Length..], System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out tipId);
    }

    /// <inheritdoc />
    public Task<StepResult> ExecuteAsync(RunStepContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        var enabled = _sources.ListEnabled();
        var delivered = enabled.Any(s => CollectSteps.Any(step => context.GetOutput(step, SourceItems.Key(s)) is not null));
        var openTips = _tips.ListOpen();
        if (!delivered && openTips.Count == 0)
        {
            return Task.FromResult(StepResult.Failed(enabled.Count == 0 ? NoSources : AllSourcesFailed));
        }

        var now = _time.GetUtcNow();
        var earlierTipCandidates = new List<long>();
        foreach (var tip in openTips)
        {
            if (_findings.AddIfNew(ToFinding(tip, now)) is null
                && _findings.Find(null, TipExternalId(tip.Id))?.CandidateId is { } candidateId)
            {
                Reopen(candidateId);
                earlierTipCandidates.Add(candidateId);
            }
        }

        var merger = new CandidateMerger(_candidates, _findings);
        var touched = merger.Merge(context.RunId, _findings.ListUnassignedSince(context.Run.CollectSince));
        var result = touched.Concat(earlierTipCandidates).Distinct().ToList();
        return Task.FromResult(StepResult.Done(JsonSerializer.Serialize(new { candidates = result, tips = openTips.Count })));
    }

    private void Reopen(long candidateId)
    {
        // Ein offener Tipp aus einem früheren Lauf wird wieder vorbewertet und ausgewählt.
        if (_candidates.Get(candidateId)?.Status is CandidateStatus.Scored or CandidateStatus.Rejected)
        {
            _candidates.SetStatus(candidateId, CandidateStatus.New);
        }
    }

    private static Finding ToFinding(Tip tip, DateTimeOffset now) => new()
    {
        SourceId = null,
        ExternalId = TipExternalId(tip.Id),
        Url = tip.Url,
        Title = tip.Url,
        Text = tip.Note ?? string.Empty,
        FetchPath = FetchPath.Tip,
        FirstSeenAt = now,
    };
}
