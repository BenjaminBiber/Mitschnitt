using System.Text.Json;
using Mitschnitt.Core.Selection;
using Mitschnitt.Core.Settings;
using Mitschnitt.Core.Speech;
using Mitschnitt.Core.Storage.Repositories;

namespace Mitschnitt.Core.Pipeline.Steps;

/// <summary>
/// Schritt 6 <c>SELECT</c> (contracts/pipeline-schritte.md): wählt aus den <c>SCORED</c>-Kandidaten aus <c>MERGE</c> die
/// Themen nach research.md › R14 mit dem Zeichenbudget aus <see cref="CharacterBudget"/>, legt die Folge an
/// (<c>FULL</c>, <c>SHORT</c> bei höchstens zwei Themen, <c>NOTHING</c> ohne Thema) samt Themenbeiträgen und setzt die
/// Kandidaten auf <c>SELECTED</c>. Ergebnis <c>{episodeId, kind, chars, topics[]}</c>; gibt es zum Lauf schon eine Folge
/// (Fortsetzung nach Abbruch), wird sie wiederverwendet.
/// </summary>
public sealed class SelectStep : IRunStep
{
    /// <summary>Höchstzahl der Themen einer Kurzfolge.</summary>
    public const int ShortMaxTopics = 2;

    /// <summary>Titel des Flaute-Eintrags.</summary>
    public const string NothingTitle = "Diesmal nichts Berichtenswertes";

    /// <summary><c>item_key</c> des Zeichenbudgets.</summary>
    public const string BudgetItem = "budget";

    private const string EmptyScript = """{"dialogue":[]}""";

    private readonly SettingsStore _settings;
    private readonly CandidateRepository _candidates;
    private readonly FindingRepository _findings;
    private readonly InterestRepository _interests;
    private readonly EpisodeRepository _episodes;
    private readonly EpisodeTopicRepository _episodeTopics;
    private readonly CharacterBudget _budget;
    private readonly TimeProvider _time;

    /// <summary>Erstellt den Schritt.</summary>
    public SelectStep(
        SettingsStore settings,
        CandidateRepository candidates,
        FindingRepository findings,
        InterestRepository interests,
        EpisodeRepository episodes,
        EpisodeTopicRepository episodeTopics,
        CharacterBudget budget,
        TimeProvider? time = null)
    {
        _settings = settings ?? throw new ArgumentNullException(nameof(settings));
        _candidates = candidates ?? throw new ArgumentNullException(nameof(candidates));
        _findings = findings ?? throw new ArgumentNullException(nameof(findings));
        _interests = interests ?? throw new ArgumentNullException(nameof(interests));
        _episodes = episodes ?? throw new ArgumentNullException(nameof(episodes));
        _episodeTopics = episodeTopics ?? throw new ArgumentNullException(nameof(episodeTopics));
        _budget = budget ?? throw new ArgumentNullException(nameof(budget));
        _time = time ?? TimeProvider.System;
    }

    /// <inheritdoc />
    public string Name => PipelineSteps.Select;

    /// <summary>Art der Folge nach Zahl der Themen.</summary>
    public static EpisodeKind KindFor(int topics) => topics switch
    {
        0 => EpisodeKind.Nothing,
        <= ShortMaxTopics => EpisodeKind.Short,
        _ => EpisodeKind.Full,
    };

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

            return Result(existing, budget, topics.Select(t => t.CandidateId).OfType<long>().ToList());
        }

        var interests = _interests.List();
        var selectedWeights = interests.Where(i => i.Selected).ToDictionary(i => i.Id, i => i.Weight);
        var deselected = interests.Where(i => !i.Selected).Select(i => i.Id).ToHashSet();
        var selectedAreas = interests.Where(i => i.Selected && !string.IsNullOrEmpty(i.Area)).ToDictionary(i => i.Id, i => i.Area!);

        var scored = MergedCandidates(context.GetOutput(PipelineSteps.Merge))
            .Select(_candidates.Get).OfType<Candidate>().Where(c => c.Status == CandidateStatus.Scored).ToDictionary(c => c.Id);
        var firstFindings = scored.Values.ToDictionary(c => c.Id, c => _findings.ListByCandidate(c.Id).OrderBy(f => f.FirstSeenAt).FirstOrDefault());
        var selectable = scored.Values.Select(c =>
        {
            var interestIds = ParseIds(c.InterestIds).ToList();
            var assignment = InterestWeights.InterestOf(interestIds, selectedWeights, deselected);
            var areas = interestIds.Where(selectedAreas.ContainsKey).Select(id => selectedAreas[id]).Distinct(StringComparer.Ordinal).ToList();
            return new SelectableCandidate
            {
                Id = c.Id,
                Origin = c.Origin,
                Score = c.Score ?? 0,
                Weight = assignment.Weight * AreaPriorities.FactorOf(areas, settings.AreaPriorities),
                MainTopicId = assignment.MainTopicId,
                FirstSeenAt = firstFindings[c.Id]?.FirstSeenAt ?? DateTimeOffset.MaxValue,
                Kind = c.Kind,
                Areas = areas,
            };
        });
        var picked = Ranker.Select(selectable, settings.MaxTopics, settings.MinScore, budget, settings.ShowcaseSlots,
            area => AreaPriorities.Slots(AreaPriorities.Of(settings.AreaPriorities, area)));

        var kind = KindFor(picked.Count);
        var episode = new Episode
        {
            RunId = context.RunId,
            Kind = kind,
            Title = kind == EpisodeKind.Nothing ? NothingTitle : "",
            Hook = "",
            Script = EmptyScript,
            CreatedAt = _time.GetUtcNow(),
        };
        episode = episode with { Id = _episodes.Add(episode) };

        foreach (var topic in picked)
        {
            var candidate = scored[topic.Id];
            var updateOfEpisode = candidate.UpdateOfCandidateId is { } of
                ? _episodeTopics.ListByCandidate(of).Select(t => (long?)t.EpisodeId).FirstOrDefault()
                : null;
            _episodeTopics.Add(new EpisodeTopic
            {
                EpisodeId = episode.Id,
                CandidateId = candidate.Id,
                Position = topic.Position,
                IsMain = topic.IsMain,
                IsShowcase = candidate.Kind == CandidateKind.Showcase,
                IsUpdate = candidate.UpdateOfCandidateId is not null,
                UpdateOfEpisodeId = updateOfEpisode,
                IsTip = candidate.Origin == CandidateOrigin.Tip,
                Title = firstFindings[candidate.Id]?.Title ?? "",
                Summary = "",
                Facts = "[]",
                ImageUrl = firstFindings[candidate.Id]?.ImageUrl,
            });
            _candidates.SetStatus(candidate.Id, CandidateStatus.Selected);
        }

        return Result(episode, budget, picked.Select(t => t.Id).ToList());
    }

    private static StepResult Result(Episode episode, int chars, IReadOnlyList<long> topics)
    {
        var output = JsonSerializer.Serialize(new { episodeId = episode.Id, kind = episode.Kind.ToString().ToUpperInvariant(), chars, topics });
        return episode.Kind == EpisodeKind.Nothing ? StepResult.Nothing(output) : StepResult.Done(output);
    }

    private static int ReadChars(string? output)
    {
        using var document = JsonDocument.Parse(output ?? "{}");
        return document.RootElement.TryGetProperty("chars", out var chars) && chars.TryGetInt32(out var value) ? value : 0;
    }

    private static IEnumerable<long> ParseIds(string json)
    {
        using var document = JsonDocument.Parse(json);
        return document.RootElement.ValueKind == JsonValueKind.Array
            ? document.RootElement.EnumerateArray().Where(e => e.TryGetInt64(out _)).Select(e => e.GetInt64()).ToList()
            : [];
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
