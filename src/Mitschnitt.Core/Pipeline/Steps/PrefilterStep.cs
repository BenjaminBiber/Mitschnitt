using System.Globalization;
using System.Text;
using System.Text.Json;
using Mitschnitt.Core.Channels;
using Mitschnitt.Core.Claude;
using Mitschnitt.Core.Prompts;
using Mitschnitt.Core.Settings;
using Mitschnitt.Core.Storage.Repositories;

namespace Mitschnitt.Core.Pipeline.Steps;

/// <summary>
/// Schritt 5 <c>PREFILTER</c> (specs/002-themenkanaele/contracts/pipeline.md): ordnet jede Meldung aus <c>MERGE</c> genau
/// einmal je erlaubtem Kanal ein. Ein Paket (höchstens <see cref="BatchSize"/> Meldungen mit denselben erlaubten Kanälen)
/// ist ein Aufruf; je Meldung kommen Art, ein Satz für den Überblick und je passendem Kanal Punktzahl und Stichworte zurück.
/// Dubletten gehen im Original auf, Tipps nie. Im Überblicks-Lauf gilt die Tagesobergrenze; der Rest bleibt <c>NEW</c>.
/// Schemafehler, Fehler oder Zeitüberschreitung wiederholen das Paket zweimal; danach bleibt es für den nächsten Lauf
/// liegen, Tipps darin gelten als eingeordnet ohne Kanal.
/// </summary>
public sealed class PrefilterStep : IRunStep
{
    /// <summary>Prompt- und Schemaname, zugleich Schritt für Aufruf und Buchung.</summary>
    public const string PromptName = "prefilter";

    /// <summary>Meldungen je Aufruf.</summary>
    public const int BatchSize = 40;

    /// <summary>Aufrufe je Paket (erster Versuch plus zwei Wiederholungen).</summary>
    public const int Attempts = 3;

    /// <summary>Zahl der Bewertungen je Kanal im Prompt.</summary>
    public const int RecentRatings = 20;

    /// <summary>Höchstzahl bereits eingeordneter Meldungen im Prompt (Dubletten über Pakete und Läufe hinweg).</summary>
    public const int MaxKnown = 150;

    /// <summary>Höchstlänge des Satzes für den Überblick.</summary>
    public const int MaxSentenceLength = 300;

    /// <summary>So viele Zeichen Anriss über den Titel hinaus braucht eine Meldung, damit ihr Satz belegt sein kann.</summary>
    public const int MinTeaserLength = 40;

    /// <summary><c>item_key</c> der festgehaltenen Pakete.</summary>
    public const string PlanItem = "plan";

    /// <summary>Zeitraum der behandelten Themen.</summary>
    public static readonly TimeSpan CoveredWindow = TimeSpan.FromDays(60);

    private const int MaxTextLength = 600;

    private readonly SettingsStore _settings;
    private readonly ChannelScopeFactory _scopes;
    private readonly CandidateRepository _candidates;
    private readonly FindingRepository _findings;
    private readonly ChannelItemRepository _items;
    private readonly InterestRepository _interests;
    private readonly RatingRepository _ratings;
    private readonly EpisodeTopicRepository _episodeTopics;
    private readonly IClaudeRunner _runner;
    private readonly PromptLibrary _prompts;
    private readonly string _workingDirectory;
    private readonly TimeProvider _time;
    private readonly TimeSpan _timeout;

    /// <summary>Erstellt den Schritt; <paramref name="workingDirectory"/> ist der leere Arbeitsordner der Aufrufe.</summary>
    public PrefilterStep(
        SettingsStore settings,
        ChannelScopeFactory scopes,
        CandidateRepository candidates,
        FindingRepository findings,
        ChannelItemRepository items,
        InterestRepository interests,
        RatingRepository ratings,
        EpisodeTopicRepository episodeTopics,
        IClaudeRunner runner,
        PromptLibrary prompts,
        string workingDirectory,
        TimeProvider? time = null,
        TimeSpan? timeout = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(workingDirectory);
        _settings = settings ?? throw new ArgumentNullException(nameof(settings));
        _scopes = scopes ?? throw new ArgumentNullException(nameof(scopes));
        _candidates = candidates ?? throw new ArgumentNullException(nameof(candidates));
        _findings = findings ?? throw new ArgumentNullException(nameof(findings));
        _items = items ?? throw new ArgumentNullException(nameof(items));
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

    /// <inheritdoc />
    public bool AppliesTo(RunKind kind) => true;

    /// <summary>Hinweis, wenn ein Paket nach allen Versuchen ohne Einordnung bleibt.</summary>
    public static string UnscoredNote(int batch) => $"Vorsortieren: Paket {batch} blieb ohne Einordnung; der nächste Lauf versucht es erneut.";

    /// <inheritdoc />
    public async Task<StepResult> ExecuteAsync(RunStepContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);

        // Die Pakete haben einen eigenen Checkpoint, damit sie bei Fortsetzung gleich bleiben.
        var scope = _scopes.Create();
        var planned = await context.RunItemAsync(PlanItem, _ => Task.FromResult(Plan(context, scope)), cancellationToken).ConfigureAwait(false);
        if (planned.Kind == StepResultKind.Failed)
        {
            return StepResult.Failed(planned.Message!);
        }

        var (batches, waiting) = ReadPlan(planned.Output);
        if (batches.Count == 0)
        {
            return StepResult.Done(JsonSerializer.Serialize(new { scored = 0, rejected = 0, waiting }));
        }

        Directory.CreateDirectory(_workingDirectory);
        var model = _settings.Load().Models.Prefilter;
        var covered = _episodeTopics.ListCoveredSince(_time.GetUtcNow() - CoveredWindow);

        int scored = 0, rejected = 0;
        for (var index = 0; index < batches.Count; index++)
        {
            context.ReportItem(index + 1, batches.Count);
            var number = index + 1;
            var batch = batches[index];
            var result = await context.RunItemAsync($"batch:{number}",
                ct => ScoreBatchAsync(context, number, batch, scope, model, covered, ct), cancellationToken).ConfigureAwait(false);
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

        return StepResult.Done(JsonSerializer.Serialize(new { scored, rejected, waiting }));
    }

    private StepResult Plan(RunStepContext context, ChannelScope scope)
    {
        var open = new List<(long Id, string Key, bool Assigned, DateTimeOffset Newest)>();
        foreach (var id in MergedCandidates(context.GetOutput(PipelineSteps.Merge)))
        {
            if (_candidates.Get(id) is not { Status: CandidateStatus.New or CandidateStatus.Scored } candidate)
            {
                continue;
            }

            var findings = _findings.ListByCandidate(id).Where(f => !scope.IsBlocked(f)).ToList();
            var missing = scope.Allowed(findings).Select(c => c.Id).Except(candidate.ScoredChannelIds).ToList();
            if (missing.Count > 0)
            {
                open.Add((id, IdList.Format(missing), findings.Any(f => f.SourceId is { } s && scope.IsAssigned(s)),
                    findings.Max(f => f.PublishedAt ?? f.FirstSeenAt)));
            }
            else if (candidate.Status == CandidateStatus.New && (candidate.ScoredChannelIds.Count > 0 || candidate.Origin == CandidateOrigin.Tip))
            {
                // Schon für alle Kanäle eingeordnet, oder ein Tipp ohne aktiven Kanal: Er kommt trotzdem in die Folge.
                _candidates.SetStatus(id, CandidateStatus.Scored);
            }
        }

        // Zugeordnete Quellen zuerst, darin die neuesten; die Reihenfolge entscheidet, was die Tagesobergrenze noch zulässt.
        var limit = context.Run.Kind == RunKind.Overview ? RemainingToday() : int.MaxValue;
        var now = open.OrderByDescending(c => c.Assigned).ThenByDescending(c => c.Newest).ThenBy(c => c.Id).Take(limit).ToList();
        var batches = now.GroupBy(c => c.Key)
            .SelectMany(g => g.Select(c => c.Id).Chunk(BatchSize).Select(ids => new { channels = IdList.Parse(g.Key), candidates = ids }));
        return StepResult.Done(JsonSerializer.Serialize(new { batches, waiting = open.Count - now.Count }));
    }

    private int RemainingToday()
    {
        var zone = _time.LocalTimeZone;
        var midnight = TimeZoneInfo.ConvertTime(_time.GetUtcNow(), zone).Date;
        var start = new DateTimeOffset(midnight, zone.GetUtcOffset(midnight));
        return Math.Max(0, _settings.Load().Overview.MaxClassificationsPerDay - _candidates.CountScoredByOverviewSince(start));
    }

    private async Task<StepResult> ScoreBatchAsync(
        RunStepContext context,
        int number,
        PlannedBatch planned,
        ChannelScope scope,
        string model,
        IReadOnlyList<EpisodeTopic> covered,
        CancellationToken cancellationToken)
    {
        var batch = planned.Candidates.Select(_candidates.Get).OfType<Candidate>()
            .Where(c => c.Status is CandidateStatus.New or CandidateStatus.Scored).ToList();
        var channels = scope.Active.Where(c => planned.Channels.Contains(c.Id)).ToList();
        if (batch.Count == 0 || channels.Count == 0)
        {
            return Counted(0, 0);
        }

        var batchIds = batch.Select(c => c.Id).ToHashSet();
        var findings = batch.ToDictionary(c => c.Id, c => _findings.ListByCandidate(c.Id).Where(f => !scope.IsBlocked(f)).ToList());
        var interests = channels.ToDictionary(c => c.Id, c => _interests.ListByChannel(c.Id));
        var known = _candidates.ListFresh(CandidateStatus.Scored, scope.EarliestFresh, MaxKnown).Where(c => !batchIds.Contains(c.Id)).ToList();
        var request = new ClaudeRequest
        {
            RunId = context.RunId,
            Step = PromptName,
            ItemKey = $"batch:{number}",
            Model = model,
            Tools = ClaudeTools.None,
            SystemPrompt = _prompts.SystemRules(includeStyle: true),
            Prompt = QuoteBlock.Intro + "\n\n" + _prompts.Render(PromptName, new Dictionary<string, string>
            {
                ["channels"] = string.Join("\n\n", channels.Select(c => ChannelBlock(c, interests[c.Id]))),
                ["known"] = known.Count == 0 ? "(keine)" : QuoteBlock.Wrap("bekannt", string.Join('\n', known.Select(KnownLine))),
                ["covered"] = covered.Count == 0 ? "(keine)" : QuoteBlock.Wrap("behandelt", string.Join('\n', covered.Select(CoveredLine))),
                ["candidates"] = CandidateBlocks(batch, findings),
            }),
            JsonSchema = _prompts.GetSchema(PromptName).Json,
            WorkingDirectory = _workingDirectory,
            Timeout = _timeout,
        };

        if (await CallAsync(request, cancellationToken).ConfigureAwait(false) is not { } answers)
        {
            context.AddNote(UnscoredNote(number));
            foreach (var tip in batch.Where(c => c.Origin == CandidateOrigin.Tip))
            {
                _candidates.SetStatus(tip.Id, CandidateStatus.Scored);
            }

            return Counted(0, 0);
        }

        var now = _time.GetUtcNow();
        var knownIds = known.Select(c => c.Id).ToHashSet();
        var coveredIds = covered.Select(t => t.CandidateId!.Value).ToHashSet();
        var originals = Originals(batch, answers, batchIds, knownIds);
        var keywords = interests.ToDictionary(i => i.Key, i => i.Value.Select(k => k.Id).ToHashSet());

        foreach (var candidate in batch.Where(c => !originals.ContainsKey(c.Id)))
        {
            Store(context.RunId, candidate, answers.GetValueOrDefault(candidate.Id), channels, keywords, findings[candidate.Id], coveredIds, now);
        }

        foreach (var (duplicateId, originalId) in originals)
        {
            AddMissingChannels(originalId, Hits(answers[duplicateId], keywords), channels, now);
            _candidates.MarkDuplicate(duplicateId, originalId, now, context.RunId);
        }

        return Counted(batch.Count - originals.Count, originals.Count);
    }

    private async Task<Dictionary<long, JsonElement>?> CallAsync(ClaudeRequest request, CancellationToken cancellationToken)
    {
        for (var attempt = 0; attempt < Attempts; attempt++)
        {
            var outcome = await _runner.RunAsync(request, cancellationToken).ConfigureAwait(false);
            switch (outcome.Kind)
            {
                case ClaudeOutcomeKind.UsageLimit:
                    throw new RunPauseException(RunPauseReason.UsageLimit, "Nutzungslimit des Claude-Abos erreicht – der Lauf wird automatisch fortgesetzt.");
                case ClaudeOutcomeKind.Auth or ClaudeOutcomeKind.NotInstalled:
                    throw new RunBlockedException(string.IsNullOrWhiteSpace(outcome.Message) ? $"Claude nicht nutzbar ({outcome.Kind})." : outcome.Message,
                        outcome.Kind == ClaudeOutcomeKind.Auth);
                case ClaudeOutcomeKind.Ok when outcome.StructuredJson is not null && ParseItems(outcome.StructuredJson) is { } items:
                    return items;
            }
        }

        return null;
    }

    private void Store(
        long runId, Candidate candidate, JsonElement answer, IReadOnlyList<Channel> channels, Dictionary<long, HashSet<long>> keywords,
        IReadOnlyList<Finding> findings, HashSet<long> coveredIds, DateTimeOffset now)
    {
        var answered = answer.ValueKind == JsonValueKind.Object;
        var hits = answered ? Hits(answer, keywords) : [];
        foreach (var hit in hits)
        {
            _items.Upsert(new ChannelItem
            {
                ChannelId = hit.ChannelId, CandidateId = candidate.Id, Score = hit.Score, InterestIds = hit.InterestIds, ScoredAt = now,
            });
        }

        var updateOf = answered && OptionalId(answer, "updateOfCoveredId") is { } u && coveredIds.Contains(u) && u != candidate.Id ? u : (long?)null;
        var kind = answered && Enum.TryParse<CandidateKind>(answer.GetProperty("kind").GetString(), ignoreCase: true, out var k) ? k : candidate.Kind;
        _candidates.SetClassification(candidate with
        {
            Kind = kind,
            Score = hits.Select(h => h.Score).Append(candidate.Score ?? 0).Max(),
            InterestIds = IdList.Format(hits.SelectMany(h => h.InterestIds).Concat(IdList.Parse(candidate.InterestIds))),
            UpdateOfCandidateId = updateOf ?? candidate.UpdateOfCandidateId,
            Sentence = candidate.Sentence ?? (answered ? Sentence(answer, findings) : null),
            ScoredAt = now,
            ScoredRunId = runId,
            ScoredChannelIds = [.. candidate.ScoredChannelIds, .. channels.Select(c => c.Id)],
        });
    }

    /// <summary>Kommt die Dublette aus einer Quelle eines weiteren Kanals, gehört das Original damit auch dorthin.</summary>
    private void AddMissingChannels(long originalId, IReadOnlyList<Hit> hits, IReadOnlyList<Channel> channels, DateTimeOffset now)
    {
        if (_candidates.Get(originalId) is not { } original)
        {
            return;
        }

        var missing = channels.Select(c => c.Id).Except(original.ScoredChannelIds).ToList();
        var added = hits.Where(h => missing.Contains(h.ChannelId)).ToList();
        if (missing.Count == 0)
        {
            return;
        }

        foreach (var hit in added)
        {
            _items.Upsert(new ChannelItem
            {
                ChannelId = hit.ChannelId, CandidateId = originalId, Score = hit.Score, InterestIds = hit.InterestIds, ScoredAt = now,
            });
        }

        _candidates.SetClassification(original with
        {
            Score = added.Select(h => h.Score).Append(original.Score ?? 0).Max(),
            InterestIds = IdList.Format(added.SelectMany(h => h.InterestIds).Concat(IdList.Parse(original.InterestIds))),
            ScoredChannelIds = [.. original.ScoredChannelIds, .. missing],
        });
    }

    /// <summary>Dublette → Original. Ketten enden beim letzten Original, Kreise und Tipps bleiben eigenständig.</summary>
    private static Dictionary<long, long> Originals(
        IReadOnlyList<Candidate> batch, Dictionary<long, JsonElement> answers, HashSet<long> batchIds, HashSet<long> knownIds)
    {
        var result = new Dictionary<long, long>();
        foreach (var candidate in batch.Where(c => c.Origin != CandidateOrigin.Tip && answers.ContainsKey(c.Id)))
        {
            if (OptionalId(answers[candidate.Id], "duplicateOfId") is not { } original || !(batchIds.Contains(original) || knownIds.Contains(original)))
            {
                continue;
            }

            while (result.TryGetValue(original, out var next))
            {
                original = next;
            }

            if (original == candidate.Id)
            {
                continue;
            }

            result[candidate.Id] = original;
            foreach (var earlier in result.Where(r => r.Value == candidate.Id).Select(r => r.Key).ToList())
            {
                result[earlier] = original;
            }
        }

        return result;
    }

    private static List<Hit> Hits(JsonElement answer, Dictionary<long, HashSet<long>> keywords)
    {
        var result = new Dictionary<long, Hit>();
        foreach (var item in answer.GetProperty("channels").EnumerateArray())
        {
            if (OptionalId(item, "channelId") is not { } channelId || !keywords.TryGetValue(channelId, out var known)
                || OptionalId(item, "score") is not { } points)
            {
                continue;
            }

            var ids = item.TryGetProperty("interestIds", out var list) && list.ValueKind == JsonValueKind.Array
                ? list.EnumerateArray().Where(e => e.ValueKind == JsonValueKind.Number && e.TryGetInt64(out _)).Select(e => e.GetInt64())
                    .Where(known.Contains).Distinct().Order().ToList()
                : [];
            result[channelId] = new Hit(channelId, (int)Math.Clamp(points, 0, 100), ids);
        }

        return [.. result.Values];
    }

    private static string? Sentence(JsonElement answer, IReadOnlyList<Finding> findings)
    {
        // Ohne Anriss kennt das Sprachmodell nur den Titel; jeder Satz darüber hinaus wäre geraten.
        if (!findings.Any(f => f.Text.Replace(f.Title, "", StringComparison.Ordinal).Trim().Length >= MinTeaserLength)
            || !answer.TryGetProperty("sentence", out var value) || value.ValueKind != JsonValueKind.String)
        {
            return null;
        }

        var text = ChannelProfile.OneLine(value.GetString()!);
        return text.Length switch
        {
            0 => null,
            > MaxSentenceLength => text[..(MaxSentenceLength - 1)].TrimEnd() + "…",
            _ => text,
        };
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
                    && item.TryGetProperty("kind", out var kind) && kind.ValueKind == JsonValueKind.String
                    && item.TryGetProperty("channels", out var channels) && channels.ValueKind == JsonValueKind.Array)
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

    private static StepResult Counted(int scored, int rejected) => StepResult.Done(JsonSerializer.Serialize(new { scored, rejected }));

    private static List<long> MergedCandidates(string? output)
    {
        if (output is null)
        {
            return [];
        }

        using var document = JsonDocument.Parse(output);
        return document.RootElement.TryGetProperty("candidates", out var list) ? [.. IdList.Parse(list.GetRawText())] : [];
    }

    private static (IReadOnlyList<PlannedBatch> Batches, int Waiting) ReadPlan(string? output)
    {
        using var document = JsonDocument.Parse(output ?? """{"batches":[],"waiting":0}""");
        var root = document.RootElement;
        return (
            [.. root.GetProperty("batches").EnumerateArray().Select(b => new PlannedBatch(
                IdList.Parse(b.GetProperty("channels").GetRawText()), IdList.Parse(b.GetProperty("candidates").GetRawText())))],
            root.GetProperty("waiting").GetInt32());
    }

    private string ChannelBlock(Channel channel, IReadOnlyList<Interest> interests)
    {
        var text = new StringBuilder();
        text.Append("Name: ").Append(channel.Name).Append('\n');
        text.Append("Blickwinkel: ")
            .Append(string.IsNullOrWhiteSpace(channel.Perspective) ? "(nicht angegeben)" : ChannelProfile.OneLine(channel.Perspective)).Append('\n');
        text.Append("Stichworte (ID: Name – Gewicht):").Append(interests.Count == 0 ? " (keine)" : "").Append('\n');
        foreach (var interest in interests)
        {
            text.Append("- ").Append(interest.Id.ToString(CultureInfo.InvariantCulture)).Append(": ").Append(ChannelProfile.OneLine(interest.Name))
                .Append(" – ").Append(interest.Selected ? "Gewicht " + interest.Weight.ToString("0.0#", CultureInfo.InvariantCulture) : "abgewählt").Append('\n');
        }

        var ratings = _ratings.ListRecentForChannel(channel.Id, RecentRatings);
        text.Append("Letzte Bewertungen:").Append(ratings.Count == 0 ? " (keine)" : "").Append('\n');
        foreach (var rating in ratings)
        {
            text.Append("- ").Append(rating.Value == RatingValue.Up ? "hoch" : "runter").Append(": ").Append(ChannelProfile.OneLine(rating.Title));
            if (!string.IsNullOrWhiteSpace(rating.Reason))
            {
                text.Append(" – Grund: ").Append(ChannelProfile.OneLine(rating.Reason));
            }

            text.Append('\n');
        }

        return QuoteBlock.Wrap($"channel:{channel.Id.ToString(CultureInfo.InvariantCulture)}", text.ToString().TrimEnd('\n'));
    }

    private string KnownLine(Candidate candidate) =>
        $"- {candidate.Id.ToString(CultureInfo.InvariantCulture)}: {ChannelProfile.OneLine(_findings.ListByCandidate(candidate.Id).FirstOrDefault()?.Title ?? "")}";

    private static string CoveredLine(EpisodeTopic topic) =>
        $"- {topic.CandidateId!.Value.ToString(CultureInfo.InvariantCulture)}: {ChannelProfile.OneLine(topic.Title)}";

    private static string CandidateBlocks(IReadOnlyList<Candidate> batch, Dictionary<long, List<Finding>> findings)
    {
        var builder = new StringBuilder();
        foreach (var candidate in batch)
        {
            var text = new StringBuilder();
            foreach (var finding in findings[candidate.Id])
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

            builder.Append("Meldung ").Append(candidate.Id.ToString(CultureInfo.InvariantCulture))
                .Append(candidate.Origin == CandidateOrigin.Tip ? " (Tipp des Hörers)" : "")
                .Append(candidate.UpdateOfCandidateId is { } of ? $" (Update zu {of.ToString(CultureInfo.InvariantCulture)})" : "")
                .Append(":\n")
                .Append(QuoteBlock.Wrap($"candidate:{candidate.Id.ToString(CultureInfo.InvariantCulture)}", text.ToString().TrimEnd('\n')))
                .Append("\n\n");
        }

        return builder.ToString().TrimEnd('\n');
    }

    private sealed record PlannedBatch(IReadOnlyList<long> Channels, IReadOnlyList<long> Candidates);

    private sealed record Hit(long ChannelId, int Score, IReadOnlyList<long> InterestIds);
}
