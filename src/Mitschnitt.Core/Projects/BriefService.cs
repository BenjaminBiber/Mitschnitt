using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Mitschnitt.Core.Claude;
using Mitschnitt.Core.Prompts;
using Mitschnitt.Core.Storage.Repositories;

namespace Mitschnitt.Core.Projects;

/// <summary>
/// Erstellt und aktualisiert Projekt-Steckbriefe (data-model.md › Projekt): baut den gefilterten Lese-Schnappschuss
/// (research.md › R4), lässt Claude nur mit <c>Read,Glob,Grep</c> darin lesen und speichert das Ergebnis
/// (≤ 6.000 Zeichen). Die Notizen des Nutzers werden nie verändert.
/// </summary>
public sealed class BriefService
{
    /// <summary>Name von Schritt, Prompt und Schema.</summary>
    public const string Step = "brief";

    /// <summary>Höchstlänge des gespeicherten Steckbriefs.</summary>
    public const int MaxBriefLength = 6000;

    /// <summary>Abstand der regelmäßigen Aktualisierung.</summary>
    public static readonly TimeSpan RefreshInterval = TimeSpan.FromDays(7);

    private const int MaxSchemaRetries = 2;
    private const int MaxErrorRetries = 1;

    private static readonly JsonSerializerOptions _jsonOptions = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    private readonly ProjectRepository _projects;
    private readonly IClaudeRunner _claude;
    private readonly PromptLibrary _prompts;
    private readonly ProjectSnapshotBuilder _snapshots;
    private readonly string _workRoot;
    private readonly Func<string> _model;
    private readonly TimeProvider _time;
    private readonly ILogger _logger;

    /// <summary>Erzeugt den Dienst.</summary>
    /// <param name="projects">Projekte.</param>
    /// <param name="claude">Claude-Aufrufe.</param>
    /// <param name="prompts">Prompt <c>brief</c> und Schema.</param>
    /// <param name="snapshots">Baut den Lese-Schnappschuss.</param>
    /// <param name="time">Uhr; Standard ist die Systemuhr.</param>
    /// <param name="logger">Protokoll.</param>
    /// <param name="workRoot">Arbeitsordner der Claude-Aufrufe (<c>AppPaths.Work</c>); Schnappschüsse liegen unter <c>brief\&lt;id&gt;</c>.</param>
    /// <param name="model">Liefert das Modell aus <c>settings.models.brief</c>.</param>
    public BriefService(
        ProjectRepository projects,
        IClaudeRunner claude,
        PromptLibrary prompts,
        ProjectSnapshotBuilder snapshots,
        string workRoot,
        Func<string> model,
        TimeProvider? time = null,
        ILogger<BriefService>? logger = null)
    {
        _projects = projects;
        _claude = claude;
        _prompts = prompts;
        _snapshots = snapshots;
        _workRoot = workRoot;
        _model = model;
        _time = time ?? TimeProvider.System;
        _logger = (ILogger?)logger ?? NullLogger.Instance;
    }

    /// <summary>Zeitgrenze eines Aufrufs.</summary>
    public TimeSpan Timeout { get; init; } = TimeSpan.FromMinutes(10);

    /// <summary>
    /// Ist der Steckbrief fällig? Eingeschaltete Projekte ohne fertigen Steckbrief sofort, sonst eine Woche nach der
    /// letzten Aktualisierung bzw. dem letzten Versuch.
    /// </summary>
    public static bool IsDue(Project project, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(project);
        if (!project.Enabled)
        {
            return false;
        }

        return project.BriefStatus == BriefStatus.Pending
            || project.BriefUpdatedAt is null
            || now - project.BriefUpdatedAt.Value >= RefreshInterval;
    }

    /// <summary>
    /// Aktualisiert den Steckbrief eines Projekts. Ohne <paramref name="force"/> entfällt der Claude-Aufruf, wenn der
    /// Schnappschuss-Hash gleich geblieben ist und ein fertiger Steckbrief vorliegt.
    /// </summary>
    public async Task<BriefRefreshResult> RefreshAsync(long projectId, bool force, CancellationToken cancellationToken)
    {
        var project = _projects.Get(projectId)
            ?? throw new InvalidOperationException($"Projekt {projectId} nicht gefunden.");
        var workDirectory = Path.Combine(_workRoot, Step, projectId.ToString(System.Globalization.CultureInfo.InvariantCulture));

        ProjectSnapshot snapshot;
        try
        {
            if (Directory.Exists(workDirectory))
            {
                Directory.Delete(workDirectory, recursive: true);
            }

            snapshot = _snapshots.Build(project.Path, workDirectory);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _logger.LogWarning(ex, "Projektordner von {ProjectId} fehlt oder ist unlesbar.", projectId);
            _projects.SetBrief(projectId, project.Brief, BriefStatus.Stale, _time.GetUtcNow(), project.SnapshotHash);
            return new BriefRefreshResult(BriefStatus.Stale, null, ex.Message);
        }

        if (!force && project.BriefStatus == BriefStatus.Ready && project.Brief is not null && project.SnapshotHash == snapshot.Hash)
        {
            _projects.SetBrief(projectId, project.Brief, BriefStatus.Ready, _time.GetUtcNow(), snapshot.Hash);
            TryDelete(workDirectory);
            return new BriefRefreshResult(BriefStatus.Ready, null);
        }

        var outcome = await CallAsync(project, workDirectory, cancellationToken).ConfigureAwait(false);
        if (outcome.Kind == ClaudeOutcomeKind.Ok && Normalize(outcome.StructuredJson!) is { } brief)
        {
            _projects.SetBrief(projectId, brief, BriefStatus.Ready, _time.GetUtcNow(), snapshot.Hash);
            TryDelete(workDirectory);
            return new BriefRefreshResult(BriefStatus.Ready, outcome.Kind);
        }

        if (outcome.Kind is ClaudeOutcomeKind.Auth or ClaudeOutcomeKind.UsageLimit or ClaudeOutcomeKind.NotInstalled)
        {
            // Claude ist gerade nicht nutzbar: Zustand bleibt, der nächste Durchgang versucht es erneut.
            _logger.LogWarning("Steckbrief {ProjectId} verschoben: {Kind} {Message}", projectId, outcome.Kind, outcome.Message);
            return new BriefRefreshResult(project.BriefStatus, outcome.Kind, outcome.Message);
        }

        _logger.LogWarning("Steckbrief {ProjectId} fehlgeschlagen: {Kind} {Message}", projectId, outcome.Kind, outcome.Message);
        _projects.SetBrief(projectId, project.Brief, BriefStatus.Failed, _time.GetUtcNow(), project.SnapshotHash);
        return new BriefRefreshResult(BriefStatus.Failed, outcome.Kind, outcome.Message ?? "Steckbrief ungültig.");
    }

    private async Task<ClaudeOutcome> CallAsync(Project project, string workDirectory, CancellationToken cancellationToken)
    {
        var prompt = _prompts.Render(Step, new Dictionary<string, string>
        {
            ["name"] = project.Name,
            ["treeFile"] = ProjectSnapshotBuilder.TreeFileName,
        });
        var schema = _prompts.GetSchema(Step).Json;
        var schemaRetries = 0;
        var errorRetries = 0;
        string? hint = null;

        while (true)
        {
            var outcome = await _claude.RunAsync(new ClaudeRequest
            {
                Step = Step,
                ItemKey = project.Id.ToString(System.Globalization.CultureInfo.InvariantCulture),
                Model = _model(),
                Tools = ClaudeTools.ReadOnlyFiles,
                SystemPrompt = _prompts.SystemRules(includeStyle: false),
                Prompt = hint is null ? prompt : prompt + "\n\n" + hint,
                JsonSchema = schema,
                WorkingDirectory = workDirectory,
                Timeout = Timeout,
            }, cancellationToken).ConfigureAwait(false);

            if (outcome.Kind == ClaudeOutcomeKind.Ok && outcome.StructuredJson is not null && Normalize(outcome.StructuredJson) is null)
            {
                outcome = outcome with { Kind = ClaudeOutcomeKind.SchemaError, Message = "Steckbrief ist kein gültiges JSON-Objekt." };
            }

            switch (outcome.Kind)
            {
                case ClaudeOutcomeKind.SchemaError when schemaRetries < MaxSchemaRetries:
                    schemaRetries++;
                    hint = "Die vorige Ausgabe verletzte das Schema: " + outcome.Message + " Halte dich genau an das Schema.";
                    continue;
                case ClaudeOutcomeKind.Timeout or ClaudeOutcomeKind.Error when errorRetries < MaxErrorRetries:
                    errorRetries++;
                    continue;
                default:
                    return outcome;
            }
        }
    }

    /// <summary>
    /// Bringt den Steckbrief in die gespeicherte Form <c>{purpose, stack, structure, openIssues}</c> mit höchstens
    /// <see cref="MaxBriefLength"/> Zeichen; zu lange Steckbriefe verlieren offene Punkte von hinten.
    /// </summary>
    public static string? Normalize(string json)
    {
        JsonObject? source;
        try
        {
            source = JsonNode.Parse(json) as JsonObject;
        }
        catch (JsonException)
        {
            return null;
        }

        if (source is null
            || source["purpose"] is not JsonValue purpose
            || source["stack"] is not JsonValue stack
            || source["structure"] is not JsonValue structure
            || source["openIssues"] is not JsonArray issues)
        {
            return null;
        }

        var openIssues = issues.OfType<JsonValue>().Select(v => v.ToString()).Take(8).ToList();
        while (true)
        {
            var brief = new JsonObject
            {
                ["purpose"] = purpose.ToString(),
                ["stack"] = stack.ToString(),
                ["structure"] = structure.ToString(),
                ["openIssues"] = new JsonArray(openIssues.Select(i => (JsonNode?)JsonValue.Create(i)).ToArray()),
            }.ToJsonString(_jsonOptions);

            if (brief.Length <= MaxBriefLength)
            {
                return brief;
            }

            if (openIssues.Count == 0)
            {
                return null;
            }

            openIssues.RemoveAt(openIssues.Count - 1);
        }
    }

    private void TryDelete(string directory)
    {
        try
        {
            if (Directory.Exists(directory))
            {
                Directory.Delete(directory, recursive: true);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _logger.LogDebug(ex, "Arbeitsordner {Directory} nicht gelöscht.", directory);
        }
    }
}
