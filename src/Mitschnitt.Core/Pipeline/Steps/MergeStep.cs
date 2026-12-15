using System.Text.Json;
using Mitschnitt.Core.Channels;
using Mitschnitt.Core.Selection;
using Mitschnitt.Core.Sources;
using Mitschnitt.Core.Storage.Repositories;

namespace Mitschnitt.Core.Pipeline.Steps;

/// <summary>
/// Schritt 4 <c>MERGE</c> (contracts/pipeline-schritte.md): übernimmt offene Tipps als Fundstücke (<see cref="FetchPath.Tip"/>)
/// und führt alle noch nicht zugeordneten Fundstücke seit <see cref="Run.CollectSince"/> über <see cref="CandidateMerger"/>
/// zu Kandidaten zusammen. Hat keine aktive Quelle etwas geliefert und gibt es weder Tipps noch offene Meldungen, scheitert der Lauf.
/// Sperrliste (spec.md › FR-059): Gesperrte Fundstücke bleiben unzugeordnet, Tipps mit gesperrter Adresse werden
/// <c>REJECTED</c>, und Kandidaten, deren Fundstücke alle gesperrt sind, fallen aus der Liste.
/// Frische, noch nicht eingeordnete Meldungen früherer Läufe kommen dazu, im Podcast-Lauf auch die eingeordneten, die
/// noch in keiner Folge waren (specs/002-themenkanaele/research.md › K6). Der Überblicks-Lauf lässt Tipps liegen.
/// Ergebnis: <c>{"candidates":[…],"tips":n,"blocked":n,"carried":n}</c>; <c>carried</c> sind die eingeordneten.
/// </summary>
public sealed class MergeStep(
    SourceRepository sources,
    FindingRepository findings,
    CandidateRepository candidates,
    TipRepository tips,
    ChannelScopeFactory scopes,
    TimeProvider? time = null,
    SourceBlockRepository? blocks = null) : IRunStep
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
    private readonly ChannelScopeFactory _scopes = scopes ?? throw new ArgumentNullException(nameof(scopes));
    private readonly TimeProvider _time = time ?? TimeProvider.System;
    private readonly SourceBlockRepository? _blocks = blocks;

    /// <inheritdoc />
    public string Name => PipelineSteps.Merge;

    /// <inheritdoc />
    public bool AppliesTo(RunKind kind) => true;

    /// <summary><c>external_id</c> des Fundstücks zu einem Tipp.</summary>
    public static string TipExternalId(long tipId) => $"tip:{tipId}";

    /// <summary>Hinweis, wie viele Fundstücke wegen der Sperrliste verworfen wurden.</summary>
    public static string BlockedNote(int count) =>
        count == 1 ? "Sperrliste: 1 Fundstück verworfen." : $"Sperrliste: {count} Fundstücke verworfen.";

    /// <summary>Grund für einen Tipp mit gesperrter Adresse.</summary>
    public static string TipBlockedReason(SourceBlock block) => $"{SourceBlocklist.Display(block)} ist gesperrt.";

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
        var blocklist = SourceBlocklist.Load(_blocks);
        var overview = context.Run.Kind == RunKind.Overview;
        var scope = _scopes.Create();
        var enabled = _sources.ListEnabled().Where(s => !blocklist.IsBlocked(s) && scope.ServesAny(s.Id)).ToList();
        var delivered = enabled.Any(s => CollectSteps.Any(step => context.GetOutput(step, SourceItems.Key(s)) is not null));
        var searches = scope.Active.Where(c => c.SearchEnabled).ToList();
        delivered |= searches.Any(c => context.GetOutput(PipelineSteps.CollectWeb, SourceItems.Key(c)) is not null);
        var openTips = new List<Tip>();
        // Tipps gehören der nächsten Folge; der Überblicks-Lauf lässt sie liegen.
        foreach (var tip in overview ? [] : _tips.ListOpen())
        {
            if (blocklist.MatchUrl(tip.Url) is { } block)
            {
                _tips.MarkRejected(tip.Id, TipBlockedReason(block));
                continue;
            }

            openTips.Add(tip);
        }

        var (pending, carried) = EarlierCandidates(scope.EarliestFresh, overview);
        // Im Überblicks-Lauf ist es kein Fehler, wenn keine Quelle direkt abfragbar ist (z. B. nur X und Reddit ohne API).
        var nothingToFetch = overview && enabled.Count + searches.Count > 0
            && enabled.All(s => context.GetCheckpoint(PipelineSteps.CollectDirect, SourceItems.Key(s)) is null);
        if (!delivered && !nothingToFetch && openTips.Count == 0 && pending.Count + carried.Count == 0)
        {
            return Task.FromResult(StepResult.Failed(
                scope.Active.Count == 0 ? PrecheckStep.NoChannel : enabled.Count + searches.Count == 0 ? NoSources : AllSourcesFailed));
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

        // Gesperrte Fundstücke bleiben unzugeordnet: Wird die Sperre im Aktualitätsfenster aufgehoben, kommen sie wieder.
        var sourcesById = blocklist.IsEmpty ? [] : _sources.List().ToDictionary(s => s.Id);
        var unassigned = _findings.ListUnassignedSince(context.Run.CollectSince);
        var allowed = unassigned.Where(f => !IsBlocked(blocklist, sourcesById, f)).ToList();
        var blocked = unassigned.Count - allowed.Count;
        if (blocked > 0)
        {
            context.AddNote(BlockedNote(blocked));
        }

        var merger = new CandidateMerger(_candidates, _findings);
        var touched = merger.Merge(context.RunId, allowed);
        var result = touched.Concat(earlierTipCandidates).Concat(pending).Concat(carried).Distinct()
            .Where(id => blocklist.IsEmpty || _findings.ListByCandidate(id).Any(f => !IsBlocked(blocklist, sourcesById, f)))
            .ToList();
        return Task.FromResult(StepResult.Done(JsonSerializer.Serialize(
            new { candidates = result, tips = openTips.Count, blocked, carried = carried.Count })));
    }

    /// <summary>
    /// Frische Meldungen früherer Läufe, die noch nicht eingeordnet sind, und – nur für die Folge – eingeordnete, die noch
    /// in keiner waren. Ob sie für einen bestimmten Kanal frisch genug sind, entscheiden die folgenden Schritte.
    /// </summary>
    private (List<long> Pending, List<long> Carried) EarlierCandidates(DateTimeOffset since, bool overview)
    {
        return (
            [.. _candidates.ListFresh(CandidateStatus.New, since).Select(c => c.Id)],
            overview ? [] : [.. _candidates.ListFresh(CandidateStatus.Scored, since).Select(c => c.Id)]);
    }

    private static bool IsBlocked(SourceBlocklist blocklist, Dictionary<long, Source> sources, Finding finding) =>
        !blocklist.IsEmpty
        && blocklist.Match(finding, finding.SourceId is { } id ? sources.GetValueOrDefault(id) : null) is not null;

    private void Reopen(long candidateId)
    {
        // Ein offener Tipp aus einem früheren Lauf, dessen Kandidat verworfen wurde, ist wieder im Rennen.
        if (_candidates.Get(candidateId)?.Status == CandidateStatus.Rejected)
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
