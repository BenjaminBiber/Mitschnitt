using System.Text.Json;
using Mitschnitt.Core.Bridge;
using Mitschnitt.Core.Channels;
using Mitschnitt.Core.Claude;
using Mitschnitt.Core.Interests;
using Mitschnitt.Core.Prompts;
using Mitschnitt.Core.Storage.Repositories;

namespace Mitschnitt.Core.Sources;

/// <summary>
/// Quellenvorschläge von Claude zu einem eigenen Thema, einer Kachel oder einer Selbstbeschreibung (research.md › R18).
/// Ein Aufruf des lokalen <c>claude</c>-Prozesses nur mit <c>WebSearch,WebFetch</c> (contracts/claude-aufruf.md), Ergebnis
/// über das Schema <c>source-suggest</c>. Danach prüft die App jeden Vorschlag: Format (<see cref="SourceValidator"/>),
/// Dubletten gegen vorhandene Quellen und den Themenkatalog, Sperrliste (<see cref="ISourceSuggestionFilter"/>) und für
/// Feeds und Seiten die Erreichbarkeit (<see cref="ISourceProbe"/>). Angelegt wird hier nichts; das geschieht erst nach
/// Bestätigung über <c>sources.addMany</c>.
/// </summary>
public sealed class SourceSuggestionService
{
    /// <summary>Name von Schritt, Prompt und Schema (Buchung im Verbrauch).</summary>
    public const string Step = "source-suggest";

    /// <summary>Höchstlänge von Thema oder Selbstbeschreibung.</summary>
    public const int MaxTopicLength = 300;

    /// <summary>Höchstzahl der Vorschläge.</summary>
    public const int MaxItems = 12;

    /// <summary>Quellenarten, die Claude vorschlagen darf.</summary>
    public static readonly IReadOnlyList<SourceType> AllowedTypes =
        [SourceType.Feed, SourceType.PageWatch, SourceType.Reddit, SourceType.YoutubeChannel, SourceType.GithubSearch, SourceType.XAccount];

    private const int MaxSchemaRetries = 2;
    private const int MaxErrorRetries = 1;
    private const int MaxParallelProbes = 4;
    private const int MaxReasonLength = 300;

    private readonly IClaudeRunner _claude;
    private readonly PromptLibrary _prompts;
    private readonly SourceRepository _sources;
    private readonly InterestRepository _interests;
    private readonly ChannelRepository _channels;
    private readonly ISourceProbe _probe;
    private readonly string _workRoot;
    private readonly Func<string> _model;
    private readonly ISourceSuggestionFilter _filter;
    private readonly SourceCatalogData _catalog;
    private readonly ClaudeCallGate? _gate;

    /// <summary>Erzeugt den Dienst.</summary>
    /// <param name="claude">Claude-Aufrufe.</param>
    /// <param name="prompts">Prompt und Schema <c>source-suggest</c>.</param>
    /// <param name="sources">Vorhandene Quellen (Dubletten).</param>
    /// <param name="interests">Themen (Profil, Thema zu <c>interestId</c>).</param>
    /// <param name="channels">Kanäle (Profil, Thema zu <c>channelId</c>).</param>
    /// <param name="probe">Erreichbarkeitsprüfung.</param>
    /// <param name="workRoot">Arbeitsordner der Aufrufe (<c>AppPaths.Work</c>); je Aufruf ein leerer Unterordner.</param>
    /// <param name="model">Liefert das Modell (<c>settings.models.webSearch</c>).</param>
    /// <param name="filter">Sperrliste; Standard lässt alles durch.</param>
    /// <param name="catalog">Themenkatalog; Standard ist der eingebettete.</param>
    /// <param name="gate">Tor für Claude-Aufrufe; ist es belegt (Lauf, Steckbrief), wird abgelehnt statt gewartet.</param>
    public SourceSuggestionService(
        IClaudeRunner claude,
        PromptLibrary prompts,
        SourceRepository sources,
        InterestRepository interests,
        ChannelRepository channels,
        ISourceProbe probe,
        string workRoot,
        Func<string> model,
        ISourceSuggestionFilter? filter = null,
        SourceCatalogData? catalog = null,
        ClaudeCallGate? gate = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(workRoot);
        _claude = claude ?? throw new ArgumentNullException(nameof(claude));
        _prompts = prompts ?? throw new ArgumentNullException(nameof(prompts));
        _sources = sources ?? throw new ArgumentNullException(nameof(sources));
        _interests = interests ?? throw new ArgumentNullException(nameof(interests));
        _channels = channels ?? throw new ArgumentNullException(nameof(channels));
        _probe = probe ?? throw new ArgumentNullException(nameof(probe));
        _workRoot = workRoot;
        _model = model ?? throw new ArgumentNullException(nameof(model));
        _filter = filter ?? AllowAllSourceSuggestions.Instance;
        _catalog = catalog ?? SourceCatalogData.Default;
        _gate = gate;
    }

    /// <summary>Zeitgrenze des Aufrufs.</summary>
    public TimeSpan Timeout { get; init; } = TimeSpan.FromMinutes(5);

    /// <summary>
    /// Lässt Claude Quellen zu <paramref name="topic"/> (Freitext), zum Thema <paramref name="interestId"/> oder zum Kanal
    /// <paramref name="channelId"/> (ohne Freitext aus Name und Blickwinkel) vorschlagen und prüft sie. Gibt nur neue, gültige, nicht gesperrte Vorschläge zurück, jeweils mit Prüfergebnis.
    /// </summary>
    /// <exception cref="BridgeException">
    /// <c>VALIDATION</c> (kein oder zu langes Thema), <c>NOT_FOUND</c> (Thema), <c>CONFLICT</c> (Claude ist gerade belegt),
    /// <c>UNAVAILABLE</c> (Claude nicht nutzbar, Limit, Zeitgrenze, Fehler).
    /// </exception>
    public async Task<IReadOnlyList<SourceSuggestion>> SuggestAsync(
        string? topic, long? interestId, CancellationToken cancellationToken = default, long? channelId = null)
    {
        var (text, channel) = ResolveTopic(topic, interestId, channelId);
        if (_gate?.IsBusy == true)
        {
            throw new BridgeException(BridgeErrorCodes.Conflict, "Claude ist gerade mit einem Lauf oder Steckbrief beschäftigt – bitte danach erneut versuchen.");
        }

        var existing = _sources.List();
        var json = await CallAsync(text, existing, cancellationToken).ConfigureAwait(false);
        var candidates = Parse(json, existing, channel);
        return await ProbeAllAsync(candidates, cancellationToken).ConfigureAwait(false);
    }

    private (string Text, long? ChannelId) ResolveTopic(string? topic, long? interestId, long? channelId)
    {
        if (interestId is { } id)
        {
            var interest = _interests.Get(id) ?? throw new BridgeException(BridgeErrorCodes.NotFound, "Dieses Thema gibt es nicht mehr.");
            var described = string.IsNullOrWhiteSpace(interest.Description) ? interest.Name : $"{interest.Name}: {interest.Description}";
            return (described, interest.ChannelId);
        }

        var channel = channelId is null
            ? null
            : _channels.Get(channelId.Value) ?? throw new BridgeException(BridgeErrorCodes.NotFound, "Diesen Kanal gibt es nicht mehr.");
        var text = topic?.Trim();
        if (string.IsNullOrEmpty(text) && channel is not null)
        {
            // Name und Blickwinkel sind beim Anlegen schon begrenzt.
            return (string.IsNullOrWhiteSpace(channel.Perspective) ? channel.Name : $"{channel.Name}: {channel.Perspective}", channel.Id);
        }

        if (string.IsNullOrEmpty(text))
        {
            throw new BridgeException(BridgeErrorCodes.Validation, "Bitte ein Thema oder eine kurze Beschreibung eintragen.");
        }

        return text.Length <= MaxTopicLength
            ? (text, channel?.Id)
            : throw new BridgeException(BridgeErrorCodes.Validation, $"Thema oder Beschreibung höchstens {MaxTopicLength} Zeichen.");
    }

    private async Task<string> CallAsync(string topic, IReadOnlyList<Source> existing, CancellationToken cancellationToken)
    {
        var prompt = QuoteBlock.Intro + "\n\n" + _prompts.Render(Step, new Dictionary<string, string>
        {
            ["topic"] = QuoteBlock.Wrap("thema", topic),
            ["profile"] = ChannelProfile.Text(_channels.ListActive(), _interests.List()),
            ["known"] = QuoteBlock.Wrap("bekannt", Known(existing)),
        });
        var schema = _prompts.GetSchema(Step).Json;
        var workDirectory = Path.Combine(_workRoot, Step, Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(workDirectory);
        using var entered = _gate is null ? null : await _gate.EnterAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var schemaRetries = 0;
            var errorRetries = 0;
            string? hint = null;
            while (true)
            {
                var outcome = await _claude.RunAsync(new ClaudeRequest
                {
                    Step = Step,
                    Model = _model(),
                    Tools = ClaudeTools.Web,
                    SystemPrompt = _prompts.SystemRules(includeStyle: false),
                    Prompt = hint is null ? prompt : prompt + "\n\n" + hint,
                    JsonSchema = schema,
                    WorkingDirectory = workDirectory,
                    Timeout = Timeout,
                }, cancellationToken).ConfigureAwait(false);

                if (outcome.Kind == ClaudeOutcomeKind.Ok && !IsResult(outcome.StructuredJson))
                {
                    outcome = outcome with { Kind = ClaudeOutcomeKind.SchemaError, Message = "Ergebnis ohne Liste „items“." };
                }

                switch (outcome.Kind)
                {
                    case ClaudeOutcomeKind.Ok:
                        return outcome.StructuredJson!;
                    case ClaudeOutcomeKind.SchemaError when schemaRetries < MaxSchemaRetries:
                        schemaRetries++;
                        hint = "Die vorige Ausgabe verletzte das Schema: " + outcome.Message + " Halte dich genau an das Schema.";
                        continue;
                    case ClaudeOutcomeKind.Timeout or ClaudeOutcomeKind.Error when errorRetries < MaxErrorRetries:
                        errorRetries++;
                        continue;
                    default:
                        throw Unavailable(outcome);
                }
            }
        }
        finally
        {
            TryDelete(workDirectory);
        }
    }

    /// <summary>Vorhandene Quellen und Katalogeinträge als Zeilen „TYP wert“; private Feeds fehlen (nur ein Verweis).</summary>
    private string Known(IReadOnlyList<Source> existing)
    {
        var lines = existing.Where(s => !PrivateFeed.IsReference(s.Value)).Select(s => (s.Type, s.Value))
            .Concat(_catalog.Entries.Select(e => (e.Type, e.Value)))
            .Select(p => $"{DbValue.FromEnum(p.Type)} {p.Value}")
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
        return lines.Count == 0 ? "(keine)" : string.Join("\n", lines);
    }

    private List<SourceSuggestion> Parse(string json, IReadOnlyList<Source> existing, long? channelId)
    {
        var seen = existing.Select(SourceKey.Of)
            .Concat(_catalog.Entries.Select(e => SourceKey.Of(e.Type, e.Value)))
            .ToHashSet();
        var result = new List<SourceSuggestion>();
        using var document = JsonDocument.Parse(json);
        foreach (var item in document.RootElement.GetProperty("items").EnumerateArray())
        {
            if (result.Count >= MaxItems)
            {
                break;
            }

            if (ToSuggestion(item, channelId) is not { } suggestion)
            {
                continue;
            }

            var key = SourceKey.Of(SourceValidator.ParseType(suggestion.Type), suggestion.Value);
            if (_filter.Allows(key.Type, key.Value) && seen.Add(key))
            {
                result.Add(suggestion);
            }
        }

        return result;
    }

    private static SourceSuggestion? ToSuggestion(JsonElement item, long? channelId)
    {
        if (item.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        try
        {
            var type = SourceValidator.ParseType(Text(item, "type"));
            if (!AllowedTypes.Contains(type))
            {
                return null;
            }

            var value = SourceValidator.NormalizeValue(type, Text(item, "value"));
            var label = SourceValidator.NormalizeLabel(Text(item, "label")) ?? value;
            var reason = Text(item, "reason")?.Trim() ?? "";
            var access = Text(item, "access")?.Trim().ToLowerInvariant() switch
            {
                "partial" => "partial",
                "paid" => "paid",
                _ => "free",
            };
            return new SourceSuggestion
            {
                Type = DbValue.FromEnum(type),
                Value = value,
                Label = label,
                ChannelIds = channelId is { } id ? [id] : [],
                Tiles = [],
                Access = access,
                Reason = reason.Length <= MaxReasonLength ? reason : reason[..MaxReasonLength].TrimEnd() + "…",
                Checked = false,
                IsShowcaseSource = SourceValidator.DefaultShowcase(type, value),
                Exists = false,
            };
        }
        catch (BridgeException)
        {
            return null; // ungültiger Wert: verworfen
        }
    }

    private async Task<IReadOnlyList<SourceSuggestion>> ProbeAllAsync(List<SourceSuggestion> candidates, CancellationToken cancellationToken)
    {
        using var slots = new SemaphoreSlim(MaxParallelProbes);
        var probed = await Task.WhenAll(candidates.Select(async candidate =>
        {
            var type = SourceValidator.ParseType(candidate.Type);
            if (type is not (SourceType.Feed or SourceType.PageWatch))
            {
                return candidate with { Probe = new ProbeResult(true, "Format geprüft; abgerufen wird beim nächsten Lauf.") };
            }

            await slots.WaitAsync(cancellationToken).ConfigureAwait(false);
            try
            {
                var result = await _probe.ProbeAsync(type, candidate.Value, cancellationToken).ConfigureAwait(false);
                return candidate with { Probe = result, Checked = result.Ok };
            }
            finally
            {
                slots.Release();
            }
        })).ConfigureAwait(false);
        return probed;
    }

    private static string? Text(JsonElement item, string name) =>
        item.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;

    private static bool IsResult(string? json)
    {
        if (json is null)
        {
            return false;
        }

        try
        {
            using var document = JsonDocument.Parse(json);
            return document.RootElement.ValueKind == JsonValueKind.Object
                && document.RootElement.TryGetProperty("items", out var items) && items.ValueKind == JsonValueKind.Array;
        }
        catch (JsonException)
        {
            return false;
        }
    }

    private static BridgeException Unavailable(ClaudeOutcome outcome) => new(BridgeErrorCodes.Unavailable, outcome.Kind switch
    {
        ClaudeOutcomeKind.Auth or ClaudeOutcomeKind.NotInstalled => "Claude ist nicht nutzbar – bitte unter Einstellungen das Claude-Konto prüfen.",
        ClaudeOutcomeKind.UsageLimit => "Das Limit des Claude-Abos ist erreicht – bitte später erneut versuchen.",
        ClaudeOutcomeKind.Timeout => "Claude hat nicht rechtzeitig geantwortet – bitte erneut versuchen.",
        _ => string.IsNullOrWhiteSpace(outcome.Message) ? "Vorschläge von Claude fehlgeschlagen." : $"Vorschläge von Claude fehlgeschlagen: {outcome.Message}",
    });

    private static void TryDelete(string directory)
    {
        try
        {
            Directory.Delete(directory, recursive: true);
        }
        catch (IOException)
        {
            // Bleibt liegen; der Arbeitsordner wird beim nächsten Aufräumen geleert.
        }
        catch (UnauthorizedAccessException)
        {
        }
    }
}
