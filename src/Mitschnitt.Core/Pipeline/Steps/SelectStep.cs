using System.Text.Json;
using Mitschnitt.Core.Channels;
using Mitschnitt.Core.Overview;
using Mitschnitt.Core.Selection;
using Mitschnitt.Core.Settings;
using Mitschnitt.Core.Speech;
using Mitschnitt.Core.Storage.Repositories;

namespace Mitschnitt.Core.Pipeline.Steps;

/// <summary>
/// Schritt 6 <c>SELECT</c> (contracts/pipeline-schritte.md): wählt aus den <c>SCORED</c>-Kandidaten aus <c>MERGE</c> die
/// Meldungen in Blöcken je Kanal (<see cref="EpisodePlanner"/>) mit dem Zeichenbudget aus <see cref="CharacterBudget"/>, legt
/// die Folge an (<c>FULL</c>, <c>SHORT</c> bei höchstens zwei vertieften Meldungen, <c>NOTHING</c> ohne Meldung) samt
/// Themenbeiträgen und setzt die Kandidaten auf <c>SELECTED</c>. Ergebnis
/// <c>{episodeId, kind, chars, topics[], briefs[], missing[]}</c>; gibt es zum Lauf schon eine Folge (Fortsetzung nach
/// Abbruch), wird sie wiederverwendet.
/// </summary>
public sealed class SelectStep : IRunStep
{
    /// <summary>Höchstzahl der vertieften Meldungen einer Kurzfolge.</summary>
    public const int ShortMaxTopics = 2;

    /// <summary>Titel des Flaute-Eintrags.</summary>
    public const string NothingTitle = "Diesmal nichts Berichtenswertes";

    /// <summary><c>item_key</c> des Zeichenbudgets.</summary>
    public const string BudgetItem = "budget";

    /// <summary>Höchstzahl der Quellenlinks einer Kurzmeldung.</summary>
    public const int MaxBriefSources = 3;

    private const string EmptyScript = """{"dialogue":[]}""";

    private readonly SettingsStore _settings;
    private readonly CandidateRepository _candidates;
    private readonly FindingRepository _findings;
    private readonly ChannelRanking _ranking;
    private readonly ChannelScopeFactory _scopes;
    private readonly EpisodeRepository _episodes;
    private readonly EpisodeTopicRepository _episodeTopics;
    private readonly CharacterBudget _budget;
    private readonly TimeProvider _time;

    /// <summary>Erstellt den Schritt.</summary>
    public SelectStep(
        SettingsStore settings,
        CandidateRepository candidates,
        FindingRepository findings,
        ChannelRanking ranking,
        ChannelScopeFactory scopes,
        EpisodeRepository episodes,
        EpisodeTopicRepository episodeTopics,
        CharacterBudget budget,
        TimeProvider? time = null)
    {
        _settings = settings ?? throw new ArgumentNullException(nameof(settings));
        _candidates = candidates ?? throw new ArgumentNullException(nameof(candidates));
        _findings = findings ?? throw new ArgumentNullException(nameof(findings));
        _ranking = ranking ?? throw new ArgumentNullException(nameof(ranking));
        _scopes = scopes ?? throw new ArgumentNullException(nameof(scopes));
        _episodes = episodes ?? throw new ArgumentNullException(nameof(episodes));
        _episodeTopics = episodeTopics ?? throw new ArgumentNullException(nameof(episodeTopics));
        _budget = budget ?? throw new ArgumentNullException(nameof(budget));
        _time = time ?? TimeProvider.System;
    }

    /// <inheritdoc />
    public string Name => PipelineSteps.Select;

    /// <summary>Art der Folge nach Zahl der vertieften Meldungen und Kurzmeldungen.</summary>
    public static EpisodeKind KindFor(int deep, int briefs) =>
        deep + briefs == 0 ? EpisodeKind.Nothing : deep <= ShortMaxTopics ? EpisodeKind.Short : EpisodeKind.Full;

    /// <inheritdoc />
    public async Task<StepResult> ExecuteAsync(RunStepContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);

        // Das Budget hat einen eigenen Checkpoint, damit es bei Fortsetzung gleich bleibt.
        var settings = _settings.Load();
        var budgetResult = await context.RunItemAsync(BudgetItem,
            _ => Task.FromResult(StepResult.Done(JsonSerializer.Serialize(new { chars = _budget.ForRun(settings) }))), cancellationToken)
            .ConfigureAwait(false);
        if (budgetResult.Kind == StepResultKind.Failed)
        {
            return StepResult.Failed(budgetResult.Message!);
        }

        var budget = ReadChars(budgetResult.Output);

        // Fortsetzung: Folge und Themen stehen schon, nur das Ergebnis fehlt im Checkpoint.
        if (_episodes.GetByRun(context.RunId) is { } existing)
        {
            var topics = _episodeTopics.ListByEpisode(existing.Id).OrderBy(t => t.Position).ToList();
            foreach (var topic in topics.Where(t => t.CandidateId is not null))
            {
                _candidates.SetStatus(topic.CandidateId!.Value, CandidateStatus.Selected);
            }

            return Result(existing, budget, topics.Where(t => t.CandidateId is not null).Select(t => (t.CandidateId!.Value, t.Depth)));
        }

        var scope = _scopes.Create();
        var channels = scope.Active.ToDictionary(c => c.Id);
        var scored = MergedCandidates(context.GetOutput(PipelineSteps.Merge))
            .Select(_candidates.Get).OfType<Candidate>().Where(c => c.Status == CandidateStatus.Scored).ToDictionary(c => c.Id);

        // Eine Meldung in mehreren Kanälen gehört in der Folge dem, in dem sie am stärksten ist.
        var ranked = scope.Active.SelectMany(c => _ranking.For(c, scope)).Where(r => scored.ContainsKey(r.Candidate.Id))
            .GroupBy(r => r.Candidate.Id).ToDictionary(g => g.Key, g => g.MaxBy(Strength)!);
        var findings = scored.Keys.ToDictionary(id => id, id => ranked.TryGetValue(id, out var r)
            ? r.Findings
            : [.. _findings.ListByCandidate(id).OrderBy(f => f.FirstSeenAt)]);
        var plan = EpisodePlanner.Plan(
            scored.Values.Where(c => ranked.ContainsKey(c.Id) || c.Origin == CandidateOrigin.Tip).Select(c => new PlannableItem
            {
                Id = c.Id,
                ChannelId = ranked.GetValueOrDefault(c.Id)?.Channel.Id,
                Strength = ranked.TryGetValue(c.Id, out var r) ? Strength(r) : 0,
                IsTip = c.Origin == CandidateOrigin.Tip,
                IsShowcase = c.Kind == CandidateKind.Showcase,
                HasSentence = !string.IsNullOrWhiteSpace(c.Sentence),
                FirstSeenAt = findings[c.Id].Select(f => f.FirstSeenAt).DefaultIfEmpty(DateTimeOffset.MaxValue).Min(),
            }),
            scope.Active, settings.MaxTopics, budget, settings.ShowcaseSlots, c => c.MaxBriefs ?? settings.MaxBriefs);

        var deep = plan.Items.Count(i => i.Depth == TopicDepth.Deep);
        var kind = KindFor(deep, plan.Items.Count - deep);
        var episode = new Episode
        {
            RunId = context.RunId,
            Kind = kind,
            Title = kind == EpisodeKind.Nothing ? NothingTitle : "",
            Hook = "",
            Script = EmptyScript,
            CreatedAt = _time.GetUtcNow(),
            MissingChannels = [.. plan.MissingChannels.Select(id => channels[id].Name)],
        };
        episode = episode with { Id = _episodes.Add(episode) };

        foreach (var item in plan.Items)
        {
            var candidate = scored[item.Id];
            var updateOfEpisode = candidate.UpdateOfCandidateId is { } of
                ? _episodeTopics.ListByCandidate(of).Select(t => (long?)t.EpisodeId).FirstOrDefault()
                : null;
            var first = findings[item.Id].Count > 0 ? findings[item.Id][0] : null;
            var brief = item.Depth == TopicDepth.Brief;
            _episodeTopics.Add(new EpisodeTopic
            {
                EpisodeId = episode.Id,
                CandidateId = candidate.Id,
                Position = item.Position,
                IsMain = item.IsMain,
                IsShowcase = candidate.Kind == CandidateKind.Showcase,
                IsUpdate = candidate.UpdateOfCandidateId is not null,
                UpdateOfEpisodeId = updateOfEpisode,
                IsTip = candidate.Origin == CandidateOrigin.Tip,
                Title = first?.Title ?? "",
                Summary = brief ? candidate.Sentence! : "",
                Facts = "[]",
                SourceUrls = brief
                    ? JsonSerializer.Serialize(findings[item.Id].Select(f => f.Url).Distinct(StringComparer.Ordinal).Take(MaxBriefSources))
                    : "[]",
                ImageUrl = first?.ImageUrl,
                ChannelId = item.ChannelId,
                ChannelName = item.ChannelId is { } channel ? channels[channel].Name : null,
                Depth = item.Depth,
            });
            _candidates.SetStatus(candidate.Id, CandidateStatus.Selected);
        }

        return Result(episode, budget, plan.Items.Select(i => (i.Id, i.Depth)));
    }

    private static double Strength(RankedItem item) => item.Rank * ChannelPriorities.Factor(item.Channel.Priority);

    private static StepResult Result(Episode episode, int chars, IEnumerable<(long Id, TopicDepth Depth)> items)
    {
        var byDepth = items.ToLookup(i => i.Depth, i => i.Id);
        var output = JsonSerializer.Serialize(new
        {
            episodeId = episode.Id,
            kind = episode.Kind.ToString().ToUpperInvariant(),
            chars,
            topics = byDepth[TopicDepth.Deep],
            briefs = byDepth[TopicDepth.Brief],
            missing = episode.MissingChannels,
        });
        return episode.Kind == EpisodeKind.Nothing ? StepResult.Nothing(output) : StepResult.Done(output);
    }

    private static int ReadChars(string? output)
    {
        using var document = JsonDocument.Parse(output ?? "{}");
        return document.RootElement.TryGetProperty("chars", out var chars) && chars.TryGetInt32(out var value) ? value : 0;
    }

    private static List<long> MergedCandidates(string? output)
    {
        if (output is null)
        {
            return [];
        }

        using var document = JsonDocument.Parse(output);
        return document.RootElement.TryGetProperty("candidates", out var list) && list.ValueKind == JsonValueKind.Array
            ? list.EnumerateArray().Select(e => e.GetInt64()).ToList()
            : [];
    }
}
