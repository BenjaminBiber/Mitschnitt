using System.Globalization;
using System.Text;
using System.Text.Json;
using Mitschnitt.Core.Channels;
using Mitschnitt.Core.Claude;
using Mitschnitt.Core.Prompts;
using Mitschnitt.Core.Settings;
using Mitschnitt.Core.Speech;
using Mitschnitt.Core.Storage.Repositories;

namespace Mitschnitt.Core.Pipeline.Steps;

/// <summary>
/// Schritt 9 <c>SCRIPT</c> (contracts/pipeline-schritte.md): schreibt aus den Blöcken je Kanal (vertiefte Themen
/// und Kurzmeldungen) und den Vorschlägen das Dialogskript im Zeichenlimit aus <c>SELECT</c>. Ist der Dialog zu lang oder beginnt er
/// falsch, folgt genau ein Korrekturaufruf (<c>script-fix</c>); danach bearbeitet <see cref="ScriptPostProcessor"/>
/// nach und entfernt wiederholte Beiträge (Zahl als <c>repeats</c> in der Ausgabe). Titel, Hook und Skript-JSON <c>{dialogue, closing?}</c> landen in der Folge.
/// </summary>
public sealed class ScriptStep : IRunStep
{
    /// <summary>Prompt- und Schemaname, zugleich Schritt für Aufruf und Buchung.</summary>
    public const string PromptName = "script";

    /// <summary>Prompt des Korrekturaufrufs.</summary>
    public const string FixPromptName = "script-fix";

    private static readonly JsonSerializerOptions BlockJson = new() { WriteIndented = true };

    private readonly SettingsStore _settings;
    private readonly EpisodeRepository _episodes;
    private readonly EpisodeTopicRepository _episodeTopics;
    private readonly IClaudeRunner _runner;
    private readonly PromptLibrary _prompts;
    private readonly string _workingDirectory;
    private readonly ChannelProfile? _profiles;
    private readonly TimeSpan _timeout;

    /// <summary>
    /// Erstellt den Schritt; <paramref name="workingDirectory"/> ist der leere Arbeitsordner der Aufrufe. Aus
    /// <paramref name="profiles"/> entsteht das Hörerprofil des Prompts.
    /// </summary>
    public ScriptStep(
        SettingsStore settings,
        EpisodeRepository episodes,
        EpisodeTopicRepository episodeTopics,
        IClaudeRunner runner,
        PromptLibrary prompts,
        string workingDirectory,
        TimeSpan? timeout = null,
        ChannelProfile? profiles = null)
    {
        _profiles = profiles;
        ArgumentException.ThrowIfNullOrWhiteSpace(workingDirectory);
        _settings = settings ?? throw new ArgumentNullException(nameof(settings));
        _episodes = episodes ?? throw new ArgumentNullException(nameof(episodes));
        _episodeTopics = episodeTopics ?? throw new ArgumentNullException(nameof(episodeTopics));
        _runner = runner ?? throw new ArgumentNullException(nameof(runner));
        _prompts = prompts ?? throw new ArgumentNullException(nameof(prompts));
        _workingDirectory = workingDirectory;
        _timeout = timeout ?? TimeSpan.FromMinutes(15);
    }

    /// <inheritdoc />
    public string Name => PipelineSteps.Script;

    /// <summary>Skript-JSON nach data-model.md: <c>{dialogue:[{speaker,text}], closing:[{text}]?}</c>.</summary>
    public static string Serialize(ScriptDraft script)
    {
        ArgumentNullException.ThrowIfNull(script);
        var dialogue = script.Dialogue.Select(t => new { speaker = t.Speaker.ToString(), text = t.Text }).ToList();
        return script.Closing.Count == 0
            ? JsonSerializer.Serialize(new { dialogue })
            : JsonSerializer.Serialize(new { dialogue, closing = script.Closing.Select(text => new { text }) });
    }

    /// <inheritdoc />
    public async Task<StepResult> ExecuteAsync(RunStepContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);

        var (episodeId, maxChars) = ReadSelect(context.GetOutput(PipelineSteps.Select));
        var topics = episodeId is null
            ? []
            : _episodeTopics.ListByEpisode(episodeId.Value).OrderBy(t => t.Position).ToList();
        if (topics.Count == 0)
        {
            return StepResult.Nothing(JsonSerializer.Serialize(new { chars = 0 }));
        }

        var settings = _settings.Load();
        var style = settings.Speech.Style;
        var suggestions = topics.Select(t => t.Suggestion).OfType<string>().Where(s => !string.IsNullOrWhiteSpace(s)).ToList();
        Directory.CreateDirectory(_workingDirectory);

        var prompt = _prompts.Render(PromptName, new Dictionary<string, string>
        {
            ["profile"] = _profiles?.ForAll() ?? ChannelProfile.Empty,
            ["style"] = StyleRule(style),
            ["closingRule"] = suggestions.Count == 0
                ? "Es gibt keine Vorschläge; `closing` bleibt leer."
                : "Stimme A, je Vorschlag ein Eintrag mit 1–2 Sätzen, ohne URLs.",
            ["maxChars"] = maxChars.ToString(CultureInfo.InvariantCulture),
            ["topics"] = TopicBlocks(topics),
            ["suggestions"] = suggestions.Count == 0
                ? "(keine)"
                : string.Join("\n\n", suggestions.Select((s, i) => QuoteBlock.Wrap($"vorschlag:{i + 1}", s))),
        });

        var draft = await CallAsync(context, settings.Models.Script, prompt, cancellationToken).ConfigureAwait(false);
        if (draft is null)
        {
            return StepResult.Failed("Skript konnte nicht erzeugt werden.");
        }

        var problems = Problems(draft, maxChars);
        if (problems.Count > 0)
        {
            var fix = _prompts.Render(FixPromptName, new Dictionary<string, string>
            {
                ["script"] = prompt,
                ["problems"] = string.Join("\n", problems),
                ["previous"] = QuoteBlock.Escape(Serialize(draft)),
            });
            draft = await CallAsync(context, settings.Models.Script, fix, cancellationToken).ConfigureAwait(false) ?? draft;
        }

        var repeats = ScriptPostProcessor.CountRepeats(draft);
        var script = ScriptPostProcessor.Process(draft, style, maxChars, suggestions.Count > 0);
        _episodes.SetScript(episodeId!.Value, script.Title, script.Hook, Serialize(script));
        var chars = ScriptPostProcessor.Chars(script.Dialogue) + script.Closing.Sum(c => c.Length);
        return StepResult.Done(JsonSerializer.Serialize(new { chars, turns = script.Dialogue.Count, closing = script.Closing.Count, repeats }));
    }

    /// <summary>Sätze für den Korrekturaufruf: falscher Anfang und Überlänge; leer, wenn alles passt.</summary>
    public static IReadOnlyList<string> Problems(ScriptDraft draft, int maxChars)
    {
        ArgumentNullException.ThrowIfNull(draft);
        var problems = new List<string>();
        if (ScriptPostProcessor.OpeningProblem(draft.Dialogue) is { } opening)
        {
            problems.Add(opening);
        }

        var chars = ScriptPostProcessor.Chars(draft.Dialogue) + draft.Closing.Sum(c => c.Length);
        if (chars > maxChars)
        {
            problems.Add($"Das Skript hat {chars} Zeichen, erlaubt sind höchstens {maxChars}. Kürze den Dialog, sodass er ins Budget passt.");
        }

        return problems;
    }

    private async Task<ScriptDraft?> CallAsync(RunStepContext context, string model, string prompt, CancellationToken cancellationToken)
    {
        var request = new ClaudeRequest
        {
            RunId = context.RunId,
            Step = PromptName,
            ItemKey = "episode",
            Model = model,
            Tools = ClaudeTools.None,
            SystemPrompt = _prompts.SystemRules(includeStyle: true),
            Prompt = QuoteBlock.Intro + "\n\n" + prompt,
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

        return outcome.Kind == ClaudeOutcomeKind.Ok && outcome.StructuredJson is not null ? Parse(outcome.StructuredJson) : null;
    }

    private static string StyleRule(SpeechStyle style)
    {
        var tags = string.Join(", ", ScriptPostProcessor.AllowedTags.Select(t => $"[{t}]"));
        return style switch
        {
            SpeechStyle.Lively => $"lebhaft. Erlaubte Regiehinweise, englisch und genau so geschrieben: {tags}. Höchstens zwei je Beitrag, so wie zwei Menschen wirklich reagieren; kein Dauerjubel. Hinweise nur im dialogue.",
            SpeechStyle.Natural => $"natürlich. Erlaubte Regiehinweise, englisch und genau so geschrieben: {tags}. Etwa jeder dritte Beitrag bekommt einen, höchstens einer je Beitrag. Hinweise nur im dialogue.",
            _ => "neutral. Schreibe keine Regiehinweise und keine eckigen Klammern.",
        };
    }

    private static string TopicBlocks(IReadOnlyList<EpisodeTopic> topics)
    {
        // Fällt das Hauptthema in der Analyse weg, rückt die nächste vertiefte Meldung nach, sonst die erste Kurzmeldung.
        var main = topics.FirstOrDefault(t => t.IsMain) ?? topics.FirstOrDefault(t => t.Depth == TopicDepth.Deep) ?? topics[0];
        var builder = new StringBuilder();
        var block = 0;
        string? channel = null;
        foreach (var topic in topics)
        {
            if (block == 0 || topic.ChannelName != channel)
            {
                block++;
                channel = topic.ChannelName;
            }

            var text = topic.Depth == TopicDepth.Brief ? JsonSerializer.Serialize(new
            {
                block,
                channel,
                type = "KURZMELDUNG",
                title = topic.Title,
                main = topic == main,
                sentence = topic.Summary,
            }, BlockJson) : JsonSerializer.Serialize(new
            {
                block,
                channel,
                type = "VERTIEFT",
                title = topic.Title,
                main = topic == main,
                summary = topic.Summary,
                facts = JsonSerializer.Deserialize<JsonElement>(topic.Facts),
                background = JsonSerializer.Deserialize<JsonElement>(topic.Background),
                openQuestions = JsonSerializer.Deserialize<JsonElement>(topic.OpenQuestions),
            }, BlockJson);
            builder.Append(QuoteBlock.Wrap($"thema:{topic.Position.ToString(CultureInfo.InvariantCulture)}", text)).Append("\n\n");
        }

        return builder.ToString().TrimEnd('\n');
    }

    private static ScriptDraft? Parse(string json)
    {
        try
        {
            using var document = JsonDocument.Parse(json);
            var root = document.RootElement;
            if (!root.TryGetProperty("dialogue", out var dialogue) || dialogue.ValueKind != JsonValueKind.Array)
            {
                return null;
            }

            var turns = dialogue.EnumerateArray()
                .Select(t => (Speaker: Text(t, "speaker"), Text: Text(t, "text").Trim()))
                .Where(t => t.Speaker is "A" or "B" && t.Text.Length > 0)
                .Select(t => new DialogueTurn(t.Speaker == "A" ? DialogueSpeaker.A : DialogueSpeaker.B, t.Text))
                .ToList();
            var closing = root.TryGetProperty("closing", out var c) && c.ValueKind == JsonValueKind.Array
                ? c.EnumerateArray().Select(e => Text(e, "text").Trim()).Where(t => t.Length > 0).ToList()
                : [];
            return new ScriptDraft(Text(root, "title").Trim(), Text(root, "hook").Trim(), turns, closing);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static string Text(JsonElement element, string name) =>
        element.ValueKind == JsonValueKind.Object && element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()!
            : "";

    private static (long? EpisodeId, int Chars) ReadSelect(string? output)
    {
        if (output is null)
        {
            return (null, 0);
        }

        using var document = JsonDocument.Parse(output);
        var root = document.RootElement;
        long? id = root.TryGetProperty("episodeId", out var e) && e.TryGetInt64(out var v) ? v : null;
        var chars = root.TryGetProperty("chars", out var c) && c.TryGetInt32(out var n) ? n : 0;
        return (id, chars);
    }
}
