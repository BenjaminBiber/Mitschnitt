using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using Mitschnitt.Core.Storage.Repositories;

namespace Mitschnitt.Core.Sources;

/// <summary>
/// Hacker News über Algolia <c>search_by_date</c> (Research R7): Stories ab 100 bzw. Show HN ab 30 Punkten, wenn
/// <see cref="Source.Value"/> keine Mindestpunkte angibt. Cursor <c>{"since":&lt;größtes created_at_i&gt;}</c>;
/// ohne Cursor gilt das Aktualitätsfenster von 7 Tagen.
/// </summary>
public sealed class HackerNewsSource : ISource
{
    /// <summary>Basisadresse der Algolia-Suche.</summary>
    public const string Endpoint = "https://hn.algolia.com/api/v1/search_by_date";

    private static readonly TimeSpan FirstWindow = TimeSpan.FromDays(7);

    private readonly HttpClient _http;
    private readonly TimeProvider _time;

    /// <summary>Erzeugt die Quelle.</summary>
    public HackerNewsSource(HttpClient http, TimeProvider time)
    {
        _http = http;
        _time = time;
    }

    /// <inheritdoc />
    public IReadOnlyCollection<SourceType> Types { get; } = [SourceType.HnStories, SourceType.HnShow];

    /// <inheritdoc />
    public async Task<SourceFetchResult> FetchAsync(Source source, CancellationToken cancellationToken = default)
    {
        var now = _time.GetUtcNow();
        var since = ReadSince(source.Cursor) ?? (now - FirstWindow).ToUnixTimeSeconds();
        var json = await _http.GetStringAsync(BuildUrl(source, since), cancellationToken).ConfigureAwait(false);
        var hits = JsonNode.Parse(json)?["hits"]?.AsArray() ?? [];

        var findings = new List<Finding>();
        var newest = since;
        foreach (var hit in hits.OfType<JsonObject>())
        {
            var id = Str(hit["objectID"]);
            var createdAt = hit["created_at_i"]?.GetValue<long>();
            if (id is null || createdAt is null || createdAt <= since)
            {
                continue;
            }

            newest = Math.Max(newest, createdAt.Value);
            var discussion = $"https://news.ycombinator.com/item?id={id}";
            findings.Add(DirectFinding.Create(
                source,
                id,
                Str(hit["url"]) ?? discussion,
                Str(hit["title"]) ?? string.Empty,
                SourceText.Clean(Str(hit["story_text"])),
                Str(hit["author"]),
                DateTimeOffset.FromUnixTimeSeconds(createdAt.Value),
                hit["points"]?.GetValue<long>(),
                now));
        }

        return new SourceFetchResult(findings, new JsonObject { ["since"] = newest }.ToJsonString());
    }

    /// <summary>Such-URL für die Quelle ab dem Zeitpunkt <paramref name="since"/> (Unix-Sekunden, exklusiv).</summary>
    public static Uri BuildUrl(Source source, long since)
    {
        var show = source.Type == SourceType.HnShow;
        var points = int.TryParse(source.Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var p) ? p : show ? 30 : 100;
        var tags = show ? "show_hn" : "story";
        var filters = Uri.EscapeDataString($"points>{points},created_at_i>{since}");
        return new Uri($"{Endpoint}?tags={tags}&numericFilters={filters}&hitsPerPage=100");
    }

    private static long? ReadSince(string? cursor)
    {
        if (string.IsNullOrWhiteSpace(cursor))
        {
            return null;
        }

        try
        {
            return JsonNode.Parse(cursor)?["since"]?.GetValue<long>();
        }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException or FormatException)
        {
            return null;
        }
    }

    private static string? Str(JsonNode? node) =>
        node is JsonValue value && value.TryGetValue<string>(out var s) && !string.IsNullOrWhiteSpace(s) ? s : null;
}
