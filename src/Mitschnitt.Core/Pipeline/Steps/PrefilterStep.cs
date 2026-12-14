using System.Globalization;
using System.Text;
using System.Text.Json;
using Mitschnitt.Core.Claude;
using Mitschnitt.Core.Interests;
using Mitschnitt.Core.Prompts;
using Mitschnitt.Core.Settings;
using Mitschnitt.Core.Sources;
using Mitschnitt.Core.Storage.Repositories;

namespace Mitschnitt.Core.Pipeline.Steps;

/// <summary>
/// Schritt 5 <c>PREFILTER</c> (contracts/pipeline-schritte.md): bewertet die <c>NEW</c>-Kandidaten aus <c>MERGE</c> in
/// Paketen à <see cref="BatchSize"/> (<c>item_key=batch:&lt;n&gt;</c>) mit Interessen samt Gewicht bzw. „abgewählt“, den
/// letzten 30 Bewertungen und den behandelten Themen der letzten 60 Tage. Ergebnis je Kandidat: Punktzahl, Art,
/// Interessen, Update-Verweis; Zustand <c>SCORED</c>, Dubletten <c>REJECTED</c> – Tipps nie. Schemafehler, Fehler oder
/// Zeitüberschreitung wiederholen das Paket zweimal, danach gilt es als <c>SCORED</c> mit 0.
/// </summary>
public sealed class PrefilterStep : IRunStep
{
    /// <summary>Prompt- und Schemaname, zugleich Schritt für Aufruf und Buchung.</summary>
    public const string PromptName = "prefilter";

    /// <summary>Kandidaten je Aufruf.</summary>
    public const int BatchSize = 60;

    /// <summary>Aufrufe je Paket (erster Versuch plus zwei Wiederholungen).</summary>
    public const int Attempts = 3;

    /// <summary>Zahl der Bewertungen im Prompt.</summary>
    public const int RecentRatings = 30;

    /// <summary>Zeitraum der behandelten Themen.</summary>
    public static readonly TimeSpan CoveredWindow = TimeSpan.FromDays(60);

    private const int MaxTextLength = 600;

    private readonly SettingsStore _settings;
    private readonly CandidateRepository _candidates;
    private readonly FindingRepository _findings;
    private readonly InterestRepository _interests;
    private readonly RatingRepository _ratings;
    private readonly EpisodeTopicRepository _episodeTopics;
    private readonly IClaudeRunner _runner;
    private readonly PromptLibrary _prompts;
    private readonly string _workingDirectory;
    private readonly TimeProvider _time;
    private readonly TimeSpan _timeout;
    private readonly SourceBlockRepository? _blocks;

    /// <summary>Erstellt den Schritt; <paramref name="workingDirectory"/> ist der leere Arbeitsordner der Aufrufe.</summary>
    public PrefilterStep(
        SettingsStore settings,
        CandidateRepository candidates,
        FindingRepository findings,
        InterestRepository interests,
        RatingRepository ratings,
        EpisodeTopicRepository episodeTopics,
        IClaudeRunner runner,
        PromptLibrary prompts,
        string workingDirectory,
        TimeProvider? time = null,
        TimeSpan? timeout = null,
        SourceBlockRepository? blocks = null)
    {
        _blocks = blocks;
        ArgumentException.ThrowIfNullOrWhiteSpace(workingDirectory);
        _settings = settings ?? throw new ArgumentNullException(nameof(settings));
        _candidates = candidates ?? throw new ArgumentNullException(nameof(candidates));
        _findings = findings ?? throw new ArgumentNullException(nameof(findings));
        _interests = interests ?? throw new ArgumentNullException(nameof(interests));
        _ratings = ratings ?? throw new ArgumentNullException(nameof(ratings));
        _episodeTopics = episodeTopics ?? throw new ArgumentNullException(nameof(episodeTopics));
        _runner = runner ?? throw new ArgumentNullException(nameof(runner));
        _prompts = prompts ?? throw new ArgumentNullException(nameof(prompts));
        _workingDirectory = workingDirectory;
        _time = time ?? TimeProvider.System;
        _timeout = timeout ?? TimeSpan.FromMinutes(10);
    }

    /// <inheritdoc />
    public string Name => PipelineSteps.Prefilter;

    /// <summary>Hinweis, wenn ein Paket nach allen Versuchen ohne Bewertung bleibt.</summary>
    public static string UnscoredNote(int batch) => $"Vorsortieren: Paket {batch} blieb ohne Bewertung.";

    /// <inheritdoc />
    public async Task<StepResult> ExecuteAsync(RunStepContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);

        // Pakete aus der festen Liste von MERGE, damit sie bei Fortsetzung gleich bleiben.
        var merged = MergedCandidates(context.GetOutput(PipelineSteps.Merge));
        var batches = merged.Chunk(BatchSize).ToList();
        if (batches.Count == 0)
        {
            return StepResult.Done(JsonSerializer.Serialize(new { scored = 0, rejected = 0 }));
        }

        Directory.CreateDirectory(_workingDirectory);
        var settings = _settings.Load();
        var model = settings.Models.Prefilter;
        var interests = _interests.List();
        var covered = _episodeTopics.ListCoveredSince(_time.GetUtcNow() - CoveredWindow);
        var background = new Dictionary<string, string>
        {
            ["profile"] = TopicAreas.Profile(interests, settings.AreaPriorities),
            ["interests"] = InterestLines(interests),
            ["ratings"] = RatingLines(_ratings.ListRecent(RecentRatings)),
            ["covered"] = CoveredLines(covered),
        };
        var knownInterests = interests.Select(i => i.Id).ToHashSet();
        var coveredIds = covered.Select(t => t.CandidateId!.Value).ToHashSet();

        int scored = 0, rejected = 0;
        for (var index = 0; index < batches.Count; index++)
        {
            context.ReportItem(index + 1, batches.Count);
            var number = index + 1;
            var ids = batches[index];
            var result = await context.RunItemAsync($"batch:{number}",
                ct => ScoreBatchAsync(context, number, ids, model, background, knownInterests, coveredIds, ct), cancellationToken)
                .ConfigureAwait(false);
            if (result.Kind == StepResultKind.Failed)
            {
                return StepResult.Failed(result.Message!);
            }

            if (result.Output is { } output)
            {
                using var document = JsonDocument.Parse(output);
                scored += document.RootElement.GetProperty("scored").GetInt32();
                rejected += document.RootElement.GetProperty("rejected").GetInt32();
            }
        }

        return StepResult.Done(JsonSerializer.Serialize(new { scored, rejected }));
    }

    private async Task<StepResult> ScoreBatchAsync(
        RunStepContext context,
        int number,
        long[] ids,
        string model,
        Dictionary<string, string> background,
        HashSet<long> knownInterests,
        HashSet<long> coveredIds,
        CancellationToken cancellationToken)
    {
        var batch = ids.Select(_candidates.Get).OfType<Candidate>().Where(c => c.Status == CandidateStatus.New).ToList();
        if (batch.Count == 0)
        {
            return StepResult.Done(JsonSerializer.Serialize(new { scored = 0, rejected = 0 }));
        }

        var values = new Dictionary<string, string>(background) { ["candidates"] = CandidateBlocks(batch) };
        var request = new ClaudeRequest
        {
            RunId = context.RunId,
            Step = PromptName,
            ItemKey = $"batch:{number}",
            Model = model,
            Tools = ClaudeTools.None,
            SystemPrompt = _prompts.SystemRules(includeStyle: false),
            Prompt = QuoteBlock.Intro + "\n\n" + _prompts.Render(PromptName, values),
            JsonSchema = _prompts.GetSchema(PromptName).Json,
            WorkingDirectory = _workingDirectory,
            Timeout = _timeout,
        };

        Dictionary<long, JsonElement>? items = null;
        for (var attempt = 0; attempt < Attempts && items is null; attempt++)
        {
            var outcome = await _runner.RunAsync(request, cancellationToken).ConfigureAwait(false);
            switch (outcome.Kind)
            {
                case ClaudeOutcomeKind.UsageLimit:
                    throw new RunPauseException(RunPauseReason.UsageLimit, "Nutzungslimit des Claude-Abos erreicht – der Lauf wird automatisch fortgesetzt.");
                case ClaudeOutcomeKind.Auth or ClaudeOutcomeKind.NotInstalled:
                    throw new RunBlockedException(string.IsNullOrWhiteSpace(outcome.Message) ? $"Claude nicht nutzbar ({outcome.Kind})." : outcome.Message,
                        outcome.Kind == ClaudeOutcomeKind.Auth);
                case ClaudeOutcomeKind.Ok when outcome.StructuredJson is not null:
                    items = ParseItems(outcome.StructuredJson);
                    break;
            }
        }

        if (items is null)
        {
            context.AddNote(UnscoredNote(number));
        }

        var batchIds = batch.Select(c => c.Id).ToHashSet();
        int scored = 0, rejected = 0;
        foreach (var candidate in batch)
        {
            if (items is null || !items.TryGetValue(candidate.Id, out var item))
            {
                _candidates.SetPrefilter(candidate.Id, 0, candidate.Kind, candidate.InterestIds, null, CandidateStatus.Scored, null);
                scored++;
                continue;
            }

            var score = Math.Clamp(item.GetProperty("score").GetInt32(), 0, 100);
            var kind = Enum.TryParse<CandidateKind>(item.GetProperty("kind").GetString(), ignoreCase: true, out var k) ? k : CandidateKind.Other;
            var interestIds = item.GetProperty("interestIds").EnumerateArray()
                .Where(e => e.ValueKind == JsonValueKind.Number && e.TryGetInt64(out _)).Select(e => e.GetInt64())
                .Where(knownInterests.Contains).Distinct().Order().ToList();
            var updateOf = OptionalId(item, "updateOfCoveredId") is { } u && coveredIds.Contains(u) && u != candidate.Id ? u : (long?)null;
            var duplicateOf = OptionalId(item, "duplicateOfId") is { } d && d != candidate.Id && batchIds.Contains(d) ? d : (long?)null;

            // Tipps werden nie verworfen.
            var reject = duplicateOf is not null && candidate.Origin != CandidateOrigin.Tip;
            _candidates.SetPrefilter(candidate.Id, score, kind, JsonSerializer.Serialize(interestIds), updateOf,
                reject ? CandidateStatus.Rejected : CandidateStatus.Scored,
                reject ? $"Dublette von Kandidat {duplicateOf}." : null);
            if (reject)
            {
                rejected++;
            }
            else
            {
                scored++;
            }
        }

        return StepResult.Done(JsonSerializer.Serialize(new { scored, rejected }));
    }

    private static Dictionary<long, JsonElement>? ParseItems(string json)
    {
        try
        {
            using var document = JsonDocument.Parse(json);
            if (!document.RootElement.TryGetProperty("items", out var items) || items.ValueKind != JsonValueKind.Array)
            {
                return null;
            }

            var result = new Dictionary<long, JsonElement>();
            foreach (var item in items.EnumerateArray())
            {
                if (item.TryGetProperty("id", out var id) && id.TryGetInt64(out var value)
                    && item.TryGetProperty("score", out var score) && score.ValueKind == JsonValueKind.Number
                    && item.TryGetProperty("kind", out var kind) && kind.ValueKind == JsonValueKind.String
                    && item.TryGetProperty("interestIds", out var interests) && interests.ValueKind == JsonValueKind.Array)
                {
                    result[value] = item.Clone();
                }
            }

            return result;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static long? OptionalId(JsonElement item, string name) =>
        item.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Number && value.TryGetInt64(out var id) ? id : null;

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

    private string CandidateBlocks(IReadOnlyList<Candidate> batch)
    {
        var builder = new StringBuilder();
        var blocklist = SourceBlocklist.Load(_blocks);
        foreach (var candidate in batch)
        {
            // Gesperrte Fundstellen (Sperre während eines angehaltenen Laufs) sieht das Sprachmodell nicht.
            var findings = _findings.ListByCandidate(candidate.Id).Where(f => blocklist.Match(f) is null);
            var text = new StringBuilder();
            foreach (var finding in findings)
            {
                text.Append(finding.Title).Append('\n').Append(finding.Url).Append('\n');
                if (finding.PublishedAt is { } published)
                {
                    text.Append(published.ToUniversalTime().ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)).Append('\n');
                }

                var body = finding.Text.Length > MaxTextLength ? finding.Text[..MaxTextLength] : finding.Text;
                if (body.Length > 0)
                {
                    text.Append(body).Append('\n');
                }
            }

            builder.Append("Kandidat ").Append(candidate.Id.ToString(CultureInfo.InvariantCulture))
                .Append(candidate.Origin == CandidateOrigin.Tip ? " (Tipp des Hörers)" : "")
                .Append(candidate.UpdateOfCandidateId is { } of ? $" (Update zu Kandidat {of.ToString(CultureInfo.InvariantCulture)})" : "")
                .Append(":\n")
                .Append(QuoteBlock.Wrap($"candidate:{candidate.Id.ToString(CultureInfo.InvariantCulture)}", text.ToString().TrimEnd('\n')))
                .Append("\n\n");
        }

        return builder.ToString().TrimEnd('\n');
    }

    private static string InterestLines(IReadOnlyList<Interest> interests) => interests.Count == 0
        ? "(keine)"
        : string.Join('\n', interests.Select(i => $"- {i.Id.ToString(CultureInfo.InvariantCulture)}: {QuoteBlock.Escape(i.Name)} – " +
            (i.Selected ? $"Gewicht {i.Weight.ToString("0.0#", CultureInfo.InvariantCulture)}" : "abgewählt")));

    private static string RatingLines(IReadOnlyList<RatedTopic> ratings) => ratings.Count == 0
        ? "(keine)"
        : string.Join('\n', ratings.Select(RatingLine));

    // Der Grund ist Text des Hörers, steht aber wie der Titel maskiert in einer Zeile.
    private static string RatingLine(RatedTopic r)
    {
        var line = $"- {(r.Value == RatingValue.Up ? "hoch" : "runter")}: {QuoteBlock.Escape(r.Title)}";
        return string.IsNullOrWhiteSpace(r.Reason)
            ? line
            : $"{line} – Grund: {QuoteBlock.Escape(r.Reason.ReplaceLineEndings(" "))}";
    }

    private static string CoveredLines(IReadOnlyList<EpisodeTopic> covered) => covered.Count == 0
        ? "(keine)"
        : string.Join('\n', covered.Select(t => $"- {t.CandidateId!.Value.ToString(CultureInfo.InvariantCulture)}: {QuoteBlock.Escape(t.Title)}"));
}
