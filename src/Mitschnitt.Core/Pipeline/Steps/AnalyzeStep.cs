using System.Globalization;
using System.Text;
using System.Text.Json;
using Mitschnitt.Core.Channels;
using Mitschnitt.Core.Claude;
using Mitschnitt.Core.Prompts;
using Mitschnitt.Core.Settings;
using Mitschnitt.Core.Sources;
using Mitschnitt.Core.Storage.Repositories;

namespace Mitschnitt.Core.Pipeline.Steps;

/// <summary>
/// Schritt 7 <c>ANALYZE</c> (contracts/pipeline-schritte.md): analysiert jedes Thema der Folge aus <c>SELECT</c> anhand
/// seiner Fundstellen mit Websuche (höchstens <see cref="MaxSourceWebCalls"/> Web-Aufrufe für die Originalquellen plus
/// <see cref="MaxBackgroundWebCallsMain"/> bzw. <see cref="MaxBackgroundWebCalls"/> für den Hintergrund,
/// <see cref="Parallelism"/> Themen gleichzeitig, <c>item_key=topic:&lt;Kandidat&gt;</c>). Ergebnis je Thema:
/// Zusammenfassung, belegte Aussagen, belegter Hintergrund, offene Fragen, Links und Vorschaubild (sonst über <see cref="IPreviewImageResolver"/>). Ein Thema mit <c>usable:false</c>,
/// ohne belegte Aussage oder mit fehlgeschlagenem Aufruf wird <c>DROPPED</c> (Tipp: <c>REJECTED</c> mit Grund) und
/// aus der Folge genommen; bleibt keines übrig, endet der Schritt mit <see cref="StepResult.Nothing"/>.
/// Sperrliste (spec.md › FR-059): Gesperrte Fundstellen gehen nicht in den Prompt, gesperrte Domains darf der Aufruf
/// nicht abrufen, und Belege, Links und Vorschaubild gesperrter Quellen werden nach dem Aufruf aussortiert; bleibt kein
/// Beleg, wird das Thema verworfen.
/// </summary>
public sealed class AnalyzeStep : IRunStep
{
    /// <summary>Prompt- und Schemaname, zugleich Schritt für Aufruf und Buchung.</summary>
    public const string PromptName = "analyze";

    /// <summary>Gleichzeitig analysierte Themen.</summary>
    public const int Parallelism = 3;

    /// <summary>Höchstzahl der Web-Aufrufe je Thema für die Originalquellen (steht im Prompt).</summary>
    public const int MaxSourceWebCalls = 6;

    /// <summary>Zusätzliche Web-Aufrufe für den Hintergrund beim Hauptthema (steht im Prompt).</summary>
    public const int MaxBackgroundWebCallsMain = 4;

    /// <summary>Zusätzliche Web-Aufrufe für den Hintergrund bei jedem weiteren Thema (steht im Prompt).</summary>
    public const int MaxBackgroundWebCalls = 2;

    /// <summary>Höchstzahl der Hintergrund-Einträge je Thema (wie <c>maxItems</c> im Schema).</summary>
    public const int MaxBackgroundItems = 4;

    private const int MaxTextLength = 4000;

    private readonly SettingsStore _settings;
    private readonly CandidateRepository _candidates;
    private readonly FindingRepository _findings;
    private readonly EpisodeTopicRepository _episodeTopics;
    private readonly TipRepository _tips;
    private readonly IClaudeRunner _runner;
    private readonly PromptLibrary _prompts;
    private readonly IPreviewImageResolver _images;
    private readonly string _workingDirectory;
    private readonly ChannelProfile? _profiles;
    private readonly TimeSpan _timeout;
    private readonly SourceBlockRepository? _blocks;

    /// <summary>
    /// Erstellt den Schritt; <paramref name="workingDirectory"/> ist der leere Arbeitsordner der Aufrufe. Aus
    /// <paramref name="profiles"/> entsteht das Hörerprofil des Prompts.
    /// </summary>
    public AnalyzeStep(
        SettingsStore settings,
        CandidateRepository candidates,
        FindingRepository findings,
        EpisodeTopicRepository episodeTopics,
        TipRepository tips,
        IClaudeRunner runner,
        PromptLibrary prompts,
        IPreviewImageResolver images,
        string workingDirectory,
        TimeSpan? timeout = null,
        ChannelProfile? profiles = null,
        SourceBlockRepository? blocks = null)
    {
        _blocks = blocks;
        _profiles = profiles;
        ArgumentException.ThrowIfNullOrWhiteSpace(workingDirectory);
        _settings = settings ?? throw new ArgumentNullException(nameof(settings));
        _candidates = candidates ?? throw new ArgumentNullException(nameof(candidates));
        _findings = findings ?? throw new ArgumentNullException(nameof(findings));
        _episodeTopics = episodeTopics ?? throw new ArgumentNullException(nameof(episodeTopics));
        _tips = tips ?? throw new ArgumentNullException(nameof(tips));
        _runner = runner ?? throw new ArgumentNullException(nameof(runner));
        _prompts = prompts ?? throw new ArgumentNullException(nameof(prompts));
        _images = images ?? throw new ArgumentNullException(nameof(images));
        _workingDirectory = workingDirectory;
        _timeout = timeout ?? TimeSpan.FromMinutes(15);
    }

    /// <inheritdoc />
    public string Name => PipelineSteps.Analyze;

    /// <summary>Hinweis zu einem verworfenen Thema.</summary>
    public static string DroppedNote(string title, string reason) => $"Analyse: Thema „{title}“ verworfen – {reason}";

    /// <summary>Grund, wenn alle Belege eines Themas von gesperrten Quellen stammen.</summary>
    public const string AllEvidenceBlocked = "alle Belege stammen von gesperrten Quellen.";

    /// <summary>Hinweis, wie viele Belege, Links oder Bilder eines Themas wegen der Sperrliste aussortiert wurden.</summary>
    public static string BlockedNote(string title, int count) =>
        $"Analyse: Thema „{title}“ – {count} {(count == 1 ? "Verweis" : "Verweise")} auf gesperrte Quellen aussortiert.";

    /// <summary><c>item_key</c> eines Themas.</summary>
    public static string ItemKey(long candidateId) => $"topic:{candidateId.ToString(CultureInfo.InvariantCulture)}";

    /// <inheritdoc />
    public async Task<StepResult> ExecuteAsync(RunStepContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);

        var episodeId = EpisodeId(context.GetOutput(PipelineSteps.Select));
        if (episodeId is null)
        {
            return StepResult.Nothing(JsonSerializer.Serialize(new { analyzed = 0, dropped = 0 }));
        }

        // Verworfene Themen sind schon aus der Folge entfernt; ihre Checkpoints zählen trotzdem mit.
        var topics = _episodeTopics.ListByEpisode(episodeId.Value).Where(t => t.CandidateId is not null && t.Depth == TopicDepth.Deep).ToList();
        Directory.CreateDirectory(_workingDirectory);
        var model = _settings.Load().Models.Analyze;

        using var gate = new SemaphoreSlim(Parallelism);
        var done = 0;
        var tasks = topics.Select(async topic =>
        {
            await gate.WaitAsync(cancellationToken).ConfigureAwait(false);
            try
            {
                var result = await context.RunItemAsync(ItemKey(topic.CandidateId!.Value),
                    ct => AnalyzeTopicAsync(context, topic, model, ct), cancellationToken).ConfigureAwait(false);
                context.ReportItem(Interlocked.Increment(ref done), topics.Count);
                return result;
            }
            finally
            {
                gate.Release();
            }
        }).ToList();
        var results = await Task.WhenAll(tasks).ConfigureAwait(false);

        if (results.FirstOrDefault(r => r.Kind == StepResultKind.Failed) is { } failed)
        {
            return StepResult.Failed(failed.Message!);
        }

        // Kurzmeldungen brauchen keine Analyse und tragen die Folge notfalls allein.
        var remaining = _episodeTopics.ListByEpisode(episodeId.Value);
        var analyzed = remaining.Count(t => t.Depth == TopicDepth.Deep);
        var output = JsonSerializer.Serialize(new { analyzed, dropped = topics.Count - analyzed });
        return remaining.Count == 0 ? StepResult.Nothing(output) : StepResult.Done(output);
    }

    private async Task<StepResult> AnalyzeTopicAsync(RunStepContext context, EpisodeTopic topic, string model, CancellationToken cancellationToken)
    {
        var candidate = _candidates.Get(topic.CandidateId!.Value)
            ?? throw new InvalidOperationException($"Kandidat {topic.CandidateId} fehlt.");
        var blocklist = SourceBlocklist.Load(_blocks);
        var findings = _findings.ListByCandidate(candidate.Id).Where(f => blocklist.Match(f) is null).ToList();
        var isTip = candidate.Origin == CandidateOrigin.Tip;
        var values = new Dictionary<string, string>
        {
            ["profile"] = _profiles?.ForChannel(topic.ChannelId) ?? ChannelProfile.Empty,
            ["title"] = QuoteBlock.Escape(topic.Title),
            ["tip"] = isTip ? " (Tipp des Hörers)" : "",
            ["sources"] = SourceBlocks(findings),
            ["blocked"] = blocklist.IsEmpty ? "(keine)" : string.Join(", ", blocklist.PromptEntries()),
            ["sourceCalls"] = MaxSourceWebCalls.ToString(CultureInfo.InvariantCulture),
            ["backgroundCalls"] = (topic.IsMain ? MaxBackgroundWebCallsMain : MaxBackgroundWebCalls).ToString(CultureInfo.InvariantCulture),
        };
        var request = new ClaudeRequest
        {
            RunId = context.RunId,
            Step = PromptName,
            ItemKey = ItemKey(candidate.Id),
            Model = model,
            Tools = ClaudeTools.Web,
            DeniedDomains = blocklist.Domains(),
            SystemPrompt = _prompts.SystemRules(includeStyle: true),
            Prompt = QuoteBlock.Intro + "\n\n" + _prompts.Render(PromptName, values),
            JsonSchema = _prompts.GetSchema(PromptName).Json,
            WorkingDirectory = _workingDirectory,
            Timeout = _timeout,
        };

        var outcome = await _runner.RunAsync(request, cancellationToken).ConfigureAwait(false);
        switch (outcome.Kind)
        {
            case ClaudeOutcomeKind.UsageLimit:
                throw new RunPauseException(RunPauseReason.UsageLimit, "Nutzungslimit des Claude-Abos erreicht – der Lauf wird automatisch fortgesetzt.");
            case ClaudeOutcomeKind.Auth or ClaudeOutcomeKind.NotInstalled:
                throw new RunBlockedException(string.IsNullOrWhiteSpace(outcome.Message) ? $"Claude nicht nutzbar ({outcome.Kind})." : outcome.Message,
                    outcome.Kind == ClaudeOutcomeKind.Auth);
        }

        var parsed = outcome.Kind == ClaudeOutcomeKind.Ok && outcome.StructuredJson is not null ? Parse(outcome.StructuredJson) : null;
        var analysis = parsed is null ? null : WithoutBlocked(parsed, blocklist);
        if (parsed is not null && Removed(parsed, analysis!) is var removed and > 0)
        {
            context.AddNote(BlockedNote(topic.Title, removed));
        }

        string? reason = analysis switch
        {
            null => "Analyse fehlgeschlagen.",
            { Usable: false } => "die Quellen geben nichts Belastbares her.",
            { Facts.Count: 0 } when parsed!.Facts.Count > 0 => AllEvidenceBlocked,
            { Facts.Count: 0 } => "keine belegte Aussage.",
            _ => null,
        };
        if (reason is not null)
        {
            return Drop(context, topic, candidate, isTip, reason);
        }

        var image = analysis!.ImageUrl
            ?? (blocklist.IsBlockedUrl(topic.ImageUrl) ? null : topic.ImageUrl)
            ?? await ResolveImageAsync(findings, blocklist, cancellationToken).ConfigureAwait(false);
        var sources = findings.Select(f => f.Url).Concat(analysis.Facts.Select(f => f.SourceUrl))
            .Where(u => !blocklist.IsBlockedUrl(u)).Distinct().ToList();
        _episodeTopics.SetAnalysis(topic.Id, analysis.Summary,
            JsonSerializer.Serialize(analysis.Facts.Select(f => new { text = f.Text, sourceUrl = f.SourceUrl })),
            JsonSerializer.Serialize(analysis.Background.Select(b => new { question = b.Question, answer = b.Answer, sourceUrl = b.SourceUrl })),
            JsonSerializer.Serialize(analysis.OpenQuestions),
            JsonSerializer.Serialize(analysis.Links.Select(l => new { type = l.Type, url = l.Url, label = l.Label })),
            JsonSerializer.Serialize(sources), image);
        return StepResult.Done(JsonSerializer.Serialize(new { usable = true, facts = analysis.Facts.Count, background = analysis.Background.Count }));
    }

    private StepResult Drop(RunStepContext context, EpisodeTopic topic, Candidate candidate, bool isTip, string reason)
    {
        if (isTip)
        {
            _candidates.SetStatus(candidate.Id, CandidateStatus.Rejected, reason);
            foreach (var finding in _findings.ListByCandidate(candidate.Id))
            {
                if (MergeStep.TryParseTipExternalId(finding.ExternalId, out var tipId))
                {
                    _tips.MarkRejected(tipId, reason);
                }
            }
        }
        else
        {
            _candidates.SetStatus(candidate.Id, CandidateStatus.Dropped, reason);
        }

        _episodeTopics.Delete(topic.Id);
        context.AddNote(DroppedNote(topic.Title, reason));
        return StepResult.Done(JsonSerializer.Serialize(new { usable = false, reason }));
    }

    private static Analysis WithoutBlocked(Analysis analysis, SourceBlocklist blocklist) => blocklist.IsEmpty
        ? analysis
        : analysis with
        {
            Facts = [.. analysis.Facts.Where(f => !blocklist.IsBlockedUrl(f.SourceUrl))],
            Background = [.. analysis.Background.Where(b => !blocklist.IsBlockedUrl(b.SourceUrl))],
            Links = [.. analysis.Links.Where(l => !blocklist.IsBlockedUrl(l.Url))],
            ImageUrl = blocklist.IsBlockedUrl(analysis.ImageUrl) ? null : analysis.ImageUrl,
        };

    private static int Removed(Analysis before, Analysis after) =>
        before.Facts.Count - after.Facts.Count + before.Background.Count - after.Background.Count
        + before.Links.Count - after.Links.Count
        + (before.ImageUrl is not null && after.ImageUrl is null ? 1 : 0);

    private async Task<string?> ResolveImageAsync(IReadOnlyList<Finding> findings, SourceBlocklist blocklist, CancellationToken cancellationToken)
    {
        foreach (var finding in findings)
        {
            if (!Uri.TryCreate(finding.Url, UriKind.Absolute, out var url) || url.Scheme is not ("http" or "https"))
            {
                continue;
            }

            try
            {
                if (await _images.ResolveAsync(url, cancellationToken).ConfigureAwait(false) is { } image && blocklist.Match(image) is null)
                {
                    return image.AbsoluteUri;
                }
            }
            catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException && !cancellationToken.IsCancellationRequested)
            {
                // Ohne Vorschaubild geht es weiter.
            }
        }

        return null;
    }

    private static string SourceBlocks(IReadOnlyList<Finding> findings)
    {
        var builder = new StringBuilder();
        foreach (var finding in findings)
        {
            var text = new StringBuilder().Append(finding.Title).Append('\n').Append(finding.Url).Append('\n');
            if (finding.PublishedAt is { } published)
            {
                text.Append(published.ToUniversalTime().ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)).Append('\n');
            }

            text.Append(finding.Text.Length > MaxTextLength ? finding.Text[..MaxTextLength] : finding.Text);
            builder.Append(QuoteBlock.Wrap($"finding:{finding.Id.ToString(CultureInfo.InvariantCulture)}", text.ToString().TrimEnd('\n')))
                .Append("\n\n");
        }

        return builder.Length == 0 ? "(keine)" : builder.ToString().TrimEnd('\n');
    }

    private static Analysis? Parse(string json)
    {
        try
        {
            using var document = JsonDocument.Parse(json);
            var root = document.RootElement;
            if (!root.TryGetProperty("usable", out var usable) || usable.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
            {
                return null;
            }

            var facts = Array(root, "facts")
                .Select(f => new Fact(Text(f, "text").Trim(), Text(f, "sourceUrl").Trim()))
                .Where(f => f.Text.Length > 0 && IsWebUrl(f.SourceUrl))
                .ToList();
            // Hintergrund aus dem Netz zählt nur mit Beleg; Hintergrund-URLs bleiben getrennt von den Fundstellen.
            var background = Array(root, "background")
                .Select(b => new BackgroundItem(Text(b, "question").Trim(), Text(b, "answer").Trim(), Text(b, "sourceUrl").Trim()))
                .Where(b => b.Question.Length > 0 && b.Answer.Length > 0 && IsWebUrl(b.SourceUrl))
                .Take(MaxBackgroundItems)
                .ToList();
            var links = Array(root, "links")
                .Select(l => new Link(Text(l, "type"), Text(l, "url").Trim(), Text(l, "label").Trim()))
                .Where(l => IsWebUrl(l.Url))
                .Take(4)
                .ToList();
            var questions = Array(root, "openQuestions")
                .Where(q => q.ValueKind == JsonValueKind.String).Select(q => q.GetString()!.Trim()).Where(q => q.Length > 0).ToList();
            var image = Text(root, "imageUrl").Trim();
            return new Analysis(usable.GetBoolean(), Text(root, "summary").Trim(), facts, background, questions, links, IsWebUrl(image) ? image : null);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static IEnumerable<JsonElement> Array(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Array ? value.EnumerateArray().ToList() : [];

    private static string Text(JsonElement element, string name) =>
        element.ValueKind == JsonValueKind.Object && element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()!
            : "";

    private static bool IsWebUrl(string value) =>
        Uri.TryCreate(value, UriKind.Absolute, out var url) && url.Scheme is "http" or "https";

    private static long? EpisodeId(string? output)
    {
        if (output is null)
        {
            return null;
        }

        using var document = JsonDocument.Parse(output);
        return document.RootElement.TryGetProperty("episodeId", out var id) && id.TryGetInt64(out var value) ? value : null;
    }

    private sealed record Analysis(bool Usable, string Summary, IReadOnlyList<Fact> Facts, IReadOnlyList<BackgroundItem> Background,
        IReadOnlyList<string> OpenQuestions, IReadOnlyList<Link> Links, string? ImageUrl);

    private sealed record Fact(string Text, string SourceUrl);

    private sealed record BackgroundItem(string Question, string Answer, string SourceUrl);

    private sealed record Link(string Type, string Url, string Label);
}
