using System.Globalization;
using System.Text;
using System.Text.Json;
using Mitschnitt.Core.Claude;
using Mitschnitt.Core.Prompts;
using Mitschnitt.Core.Settings;
using Mitschnitt.Core.Storage.Repositories;

namespace Mitschnitt.Core.Pipeline.Steps;

/// <summary>
/// Schritt 8 <c>SUGGEST</c> (contracts/pipeline-schritte.md): prüft die analysierten Themen der Folge aus <c>SELECT</c>
/// gegen die Steckbriefe (<c>READY</c>) der eingeschalteten Projekte in einem Aufruf. „Passt nicht“ ist der Normalfall;
/// nur ein passendes Thema mit bekanntem Projekt, Bereich, Idee und Nutzen bekommt den Einsatzvorschlag
/// <c>{projectId, projectName, area, idea, benefit}</c> (data-model.md › Themenbeitrag.suggestion), den <c>SCRIPT</c>
/// für den Schlussblock nutzt. Ohne Steckbriefe <see cref="StepResult.Skipped"/>; ein fehlgeschlagener Aufruf
/// lässt die Folge ohne Vorschläge und hinterlässt einen Hinweis.
/// </summary>
public sealed class SuggestStep : IRunStep
{
    /// <summary>Prompt- und Schemaname, zugleich Schritt für Aufruf und Buchung.</summary>
    public const string PromptName = "suggest";

    /// <summary>Hinweis bei fehlgeschlagenem Aufruf.</summary>
    public const string FailedNote = "Einsatzvorschläge: Aufruf fehlgeschlagen – die Folge kommt ohne Vorschläge.";

    private static readonly JsonSerializerOptions BlockJson = new() { WriteIndented = true };

    private readonly SettingsStore _settings;
    private readonly ProjectRepository _projects;
    private readonly EpisodeTopicRepository _episodeTopics;
    private readonly IClaudeRunner _runner;
    private readonly PromptLibrary _prompts;
    private readonly string _workingDirectory;
    private readonly TimeSpan _timeout;

    /// <summary>Erstellt den Schritt; <paramref name="workingDirectory"/> ist der leere Arbeitsordner der Aufrufe.</summary>
    public SuggestStep(
        SettingsStore settings,
        ProjectRepository projects,
        EpisodeTopicRepository episodeTopics,
        IClaudeRunner runner,
        PromptLibrary prompts,
        string workingDirectory,
        TimeSpan? timeout = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(workingDirectory);
        _settings = settings ?? throw new ArgumentNullException(nameof(settings));
        _projects = projects ?? throw new ArgumentNullException(nameof(projects));
        _episodeTopics = episodeTopics ?? throw new ArgumentNullException(nameof(episodeTopics));
        _runner = runner ?? throw new ArgumentNullException(nameof(runner));
        _prompts = prompts ?? throw new ArgumentNullException(nameof(prompts));
        _workingDirectory = workingDirectory;
        _timeout = timeout ?? TimeSpan.FromMinutes(10);
    }

    /// <inheritdoc />
    public string Name => PipelineSteps.Suggest;

    /// <inheritdoc />
    public async Task<StepResult> ExecuteAsync(RunStepContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);

        var projects = _projects.ListEnabled().Where(p => p.BriefStatus == BriefStatus.Ready && !string.IsNullOrWhiteSpace(p.Brief)).ToList();
        if (projects.Count == 0)
        {
            return StepResult.Skipped("Keine Projekte mit Steckbrief.");
        }

        var episodeId = EpisodeId(context.GetOutput(PipelineSteps.Select));
        var topics = episodeId is null ? [] : _episodeTopics.ListByEpisode(episodeId.Value).Where(t => t.Depth == TopicDepth.Deep).OrderBy(t => t.Position).ToList();
        if (topics.Count == 0)
        {
            return StepResult.Skipped("Keine vertieften Themen.");
        }

        Directory.CreateDirectory(_workingDirectory);
        var request = new ClaudeRequest
        {
            RunId = context.RunId,
            Step = PromptName,
            ItemKey = "episode",
            Model = _settings.Load().Models.Suggest,
            Tools = ClaudeTools.None,
            SystemPrompt = _prompts.SystemRules(includeStyle: false),
            Prompt = QuoteBlock.Intro + "\n\n" + _prompts.Render(PromptName, new Dictionary<string, string>
            {
                ["topics"] = TopicBlocks(topics),
                ["projects"] = ProjectBlocks(projects),
            }),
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

        var suggestions = outcome.Kind == ClaudeOutcomeKind.Ok && outcome.StructuredJson is not null
            ? Parse(outcome.StructuredJson, topics, projects)
            : null;
        if (suggestions is null)
        {
            context.AddNote(FailedNote);
        }

        foreach (var topic in topics)
        {
            _episodeTopics.SetSuggestion(topic.Id, suggestions?.GetValueOrDefault(topic.Id));
        }

        return StepResult.Done(JsonSerializer.Serialize(new { topics = topics.Count, suggestions = suggestions?.Count ?? 0 }));
    }

    /// <summary>
    /// Einsatzvorschläge je Themenbeitrag aus der Antwort; nur <c>fits:true</c> mit bekanntem Thema und Projekt und
    /// nicht leerem Bereich, Idee und Nutzen zählt, je Thema der erste. Null, wenn die Antwort kein gültiges JSON ist.
    /// </summary>
    public static IReadOnlyDictionary<long, string>? Parse(string json, IReadOnlyList<EpisodeTopic> topics, IReadOnlyList<Project> projects)
    {
        ArgumentNullException.ThrowIfNull(topics);
        ArgumentNullException.ThrowIfNull(projects);
        try
        {
            using var document = JsonDocument.Parse(json);
            if (!document.RootElement.TryGetProperty("items", out var items) || items.ValueKind != JsonValueKind.Array)
            {
                return null;
            }

            var topicIds = topics.Select(t => t.Id).ToHashSet();
            var byId = projects.ToDictionary(p => p.Id);
            var result = new Dictionary<long, string>();
            foreach (var item in items.EnumerateArray())
            {
                if (item.ValueKind != JsonValueKind.Object
                    || !item.TryGetProperty("fits", out var fits) || fits.ValueKind != JsonValueKind.True
                    || !(Id(item, "topicId") is { } topicId && topicIds.Contains(topicId)) || result.ContainsKey(topicId)
                    || !(Id(item, "projectId") is { } projectId && byId.TryGetValue(projectId, out var project)))
                {
                    continue;
                }

                var (area, idea, benefit) = (Text(item, "area"), Text(item, "idea"), Text(item, "benefit"));
                if (area.Length == 0 || idea.Length == 0 || benefit.Length == 0)
                {
                    continue;
                }

                result[topicId] = JsonSerializer.Serialize(new { projectId, projectName = project.Name, area, idea, benefit });
            }

            return result;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static string TopicBlocks(IReadOnlyList<EpisodeTopic> topics)
    {
        var builder = new StringBuilder();
        foreach (var topic in topics)
        {
            var text = JsonSerializer.Serialize(new
            {
                topicId = topic.Id,
                title = topic.Title,
                summary = topic.Summary,
                facts = JsonSerializer.Deserialize<JsonElement>(topic.Facts),
            }, BlockJson);
            builder.Append(QuoteBlock.Wrap($"thema:{topic.Id.ToString(CultureInfo.InvariantCulture)}", text)).Append("\n\n");
        }

        return builder.ToString().TrimEnd('\n');
    }

    private static string ProjectBlocks(IReadOnlyList<Project> projects)
    {
        var builder = new StringBuilder();
        foreach (var project in projects)
        {
            var text = new StringBuilder()
                .Append("projectId: ").Append(project.Id.ToString(CultureInfo.InvariantCulture)).Append('\n')
                .Append("Name: ").Append(project.Name).Append('\n')
                .Append("Steckbrief: ").Append(project.Brief);
            if (!string.IsNullOrWhiteSpace(project.Notes))
            {
                text.Append('\n').Append("Notizen: ").Append(project.Notes);
            }

            builder.Append(QuoteBlock.Wrap($"projekt:{project.Id.ToString(CultureInfo.InvariantCulture)}", text.ToString()))
                .Append("\n\n");
        }

        return builder.ToString().TrimEnd('\n');
    }

    private static long? Id(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Number && value.TryGetInt64(out var id) ? id : null;

    private static string Text(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString()!.Trim() : "";

    private static long? EpisodeId(string? output)
    {
        if (output is null)
        {
            return null;
        }

        using var document = JsonDocument.Parse(output);
        return document.RootElement.TryGetProperty("episodeId", out var id) && id.TryGetInt64(out var value) ? value : null;
    }
}
