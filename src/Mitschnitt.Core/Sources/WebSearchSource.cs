using System.Globalization;
using System.Text.Json;
using Mitschnitt.Core.Channels;
using Mitschnitt.Core.Claude;
using Mitschnitt.Core.Prompts;
using Mitschnitt.Core.Storage.Repositories;

namespace Mitschnitt.Core.Sources;

/// <summary>
/// Reddit- und X-Quellen über die Websuche des <c>claude</c>-Prozesses (research.md › R5, Schritt <c>COLLECT_WEB</c>):
/// ein Aufruf je Quelle; übernommen werden nur Fundstücke mit passendem Host und einem Datum im Fenster. Dazu der Suchauftrag
/// eines Themenkanals (specs/002-themenkanaele/research.md › K12), der im ganzen Netz sucht.
/// </summary>
public sealed class WebSearchSource
{
    /// <summary>Name des Schritts für Aufruf und Buchung.</summary>
    public const string StepName = "collect_web";

    /// <summary>Prompt- und Schemaname.</summary>
    public const string PromptName = "websearch";

    /// <summary>Prompt- und Schemaname des Suchauftrags.</summary>
    public const string ChannelPromptName = "channel-search";

    private const int MaxTextLength = 4000;

    private static readonly string[] RedditHosts = ["reddit.com"];
    private static readonly string[] XHosts = ["x.com", "twitter.com"];

    private readonly IClaudeRunner _runner;
    private readonly PromptLibrary _prompts;
    private readonly string _model;
    private readonly TimeSpan _timeout;
    private readonly IReadOnlyList<string> _deniedDomains;

    /// <summary>Erstellt die Quelle; <paramref name="model"/> aus <c>settings.models.webSearch</c>, <paramref name="deniedDomains"/> darf die Websuche nicht abrufen.</summary>
    public WebSearchSource(
        IClaudeRunner runner, PromptLibrary prompts, string model = "sonnet", TimeSpan? timeout = null, IReadOnlyList<string>? deniedDomains = null)
    {
        _deniedDomains = deniedDomains ?? [];
        ArgumentNullException.ThrowIfNull(runner);
        ArgumentNullException.ThrowIfNull(prompts);
        ArgumentException.ThrowIfNullOrWhiteSpace(model);
        _runner = runner;
        _prompts = prompts;
        _model = model;
        _timeout = timeout ?? TimeSpan.FromMinutes(10);
    }

    /// <summary>true für Quellen, die über die Websuche gesammelt werden (Reddit, X-Account, X-Suche).</summary>
    public static bool Supports(SourceType type) => type is SourceType.Reddit or SourceType.XAccount or SourceType.XSearch;

    /// <summary>
    /// Sammelt eine Quelle. Ein fehlgeschlagener Aufruf liefert eine leere Liste (Quelle gilt als leer).
    /// Fundstücke ohne lesbares Datum werden verworfen, da sie nicht im Fenster geprüft werden können.
    /// </summary>
    public Task<WebSearchResult> CollectAsync(
        Source source,
        DateTimeOffset since,
        DateTimeOffset now,
        long? runId,
        string workingDirectory,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(source);
        if (!Supports(source.Type))
        {
            throw new ArgumentException($"Quellentyp {source.Type} wird nicht über die Websuche gesammelt.", nameof(source));
        }

        var hosts = source.Type == SourceType.Reddit ? RedditHosts : XHosts;
        return RunAsync(PromptName, $"source:{source.Id}", new Dictionary<string, string>
        {
            ["target"] = Target(source),
            ["since"] = Since(since),
            ["hosts"] = string.Join(", ", hosts),
        }, item => ToFinding(item, hosts, since, now) is { } finding ? finding with { SourceId = source.Id } : null,
            runId, workingDirectory, cancellationToken);
    }

    /// <summary>
    /// Suchauftrag eines Themenkanals nach Blickwinkel und gewählten Stichworten. Die Fundstücke gehören nur diesem Kanal und
    /// haben keine Quelle.
    /// </summary>
    public Task<WebSearchResult> SearchAsync(
        Channel channel,
        IReadOnlyList<Interest> interests,
        DateTimeOffset since,
        DateTimeOffset now,
        long? runId,
        string workingDirectory,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(channel);
        return RunAsync(ChannelPromptName, $"channel:{channel.Id}", new Dictionary<string, string>
        {
            ["channel"] = ChannelProfile.Text([channel with { Priority = ChannelPriority.Normal }], interests),
            ["since"] = Since(since),
        }, item => ToFinding(item, null, since, now) is { } finding
            ? finding with { ChannelId = channel.Id, ExternalId = $"{ChannelScope.SearchPrefix}{channel.Id}:{finding.Url}" }
            : null,
            runId, workingDirectory, cancellationToken);
    }

    private async Task<WebSearchResult> RunAsync(
        string promptName,
        string itemKey,
        Dictionary<string, string> values,
        Func<JsonElement, Finding?> read,
        long? runId,
        string workingDirectory,
        CancellationToken cancellationToken)
    {
        var prompt = QuoteBlock.Intro + "\n\n" + _prompts.Render(promptName, values);
        var outcome = await _runner.RunAsync(new ClaudeRequest
        {
            RunId = runId,
            Step = StepName,
            ItemKey = itemKey,
            Model = _model,
            Tools = ClaudeTools.Web,
            DeniedDomains = _deniedDomains,
            SystemPrompt = _prompts.SystemRules(includeStyle: false),
            Prompt = prompt,
            JsonSchema = _prompts.GetSchema(promptName).Json,
            WorkingDirectory = workingDirectory,
            Timeout = _timeout,
        }, cancellationToken).ConfigureAwait(false);

        if (outcome.Kind != ClaudeOutcomeKind.Ok || outcome.StructuredJson is null)
        {
            return new WebSearchResult([], outcome);
        }

        var findings = new List<Finding>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        using var document = JsonDocument.Parse(outcome.StructuredJson);
        if (!document.RootElement.TryGetProperty("findings", out var items) || items.ValueKind != JsonValueKind.Array)
        {
            return new WebSearchResult([], outcome);
        }

        foreach (var item in items.EnumerateArray())
        {
            if (read(item) is { } finding && seen.Add(finding.ExternalId))
            {
                findings.Add(finding);
            }
        }

        return new WebSearchResult(findings, outcome);
    }

    /// <summary>true, wenn <paramref name="url"/> eine http(s)-Adresse auf einem der Hosts oder einer Subdomain ist.</summary>
    public static bool MatchesHost(string url, IReadOnlyCollection<string> hosts)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) || (uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeHttp))
        {
            return false;
        }

        var host = uri.IdnHost.ToLowerInvariant();
        return hosts.Any(h => host == h || host.EndsWith("." + h, StringComparison.Ordinal));
    }

    private static string Since(DateTimeOffset since) =>
        since.ToUniversalTime().ToString("yyyy-MM-dd'T'HH:mm'Z'", CultureInfo.InvariantCulture);

    /// <summary>Fundstück ohne Quelle; <paramref name="hosts"/> null lässt jede http(s)-Adresse zu.</summary>
    private static Finding? ToFinding(JsonElement item, string[]? hosts, DateTimeOffset since, DateTimeOffset now)
    {
        var url = Text(item, "url")?.Trim();
        var title = Text(item, "title")?.Trim();
        if (string.IsNullOrEmpty(url) || string.IsNullOrEmpty(title) || !(hosts is null ? IsWebAddress(url) : MatchesHost(url, hosts)))
        {
            return null;
        }

        if (!DateTimeOffset.TryParse(Text(item, "publishedAt"), CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal,
                out var publishedAt) || publishedAt < since || publishedAt > now)
        {
            return null;
        }

        var text = Text(item, "text")?.Trim() ?? "";
        return new Finding
        {
            ExternalId = url,
            Url = url,
            Title = title,
            Text = text.Length > MaxTextLength ? text[..MaxTextLength] : text,
            Author = string.IsNullOrWhiteSpace(Text(item, "author")) ? null : Text(item, "author")!.Trim(),
            PublishedAt = publishedAt,
            Engagement = item.TryGetProperty("engagement", out var e) && e.ValueKind == JsonValueKind.Number && e.TryGetInt64(out var n) ? n : null,
            FetchPath = FetchPath.WebSearch,
            FirstSeenAt = now,
        };
    }

    private static bool IsWebAddress(string url) =>
        Uri.TryCreate(url, UriKind.Absolute, out var uri) && (uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp);

    private static string? Text(JsonElement item, string name) =>
        item.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;

    private static string Target(Source source)
    {
        var (description, value) = source.Type switch
        {
            SourceType.Reddit => ("Subreddit (Name ohne r/):", SubredditName(source.Value)),
            SourceType.XAccount => ("Beiträge dieses X-Accounts (Name ohne @):", source.Value.Trim().TrimStart('@')),
            _ => ("X-Beiträge zu dieser Suchanfrage:", source.Value.Trim()),
        };
        return description + "\n" + QuoteBlock.Wrap($"source:{source.Id}", value);
    }

    private static string SubredditName(string value)
    {
        var name = value.Trim().TrimStart('/');
        return name.StartsWith("r/", StringComparison.OrdinalIgnoreCase) ? name[2..] : name;
    }
}
