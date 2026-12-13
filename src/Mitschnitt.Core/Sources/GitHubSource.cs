using System.Globalization;
using System.Net.Http.Headers;
using System.Text.Json;
using System.Text.Json.Nodes;
using Mitschnitt.Core.Storage.Repositories;

namespace Mitschnitt.Core.Sources;

/// <summary>
/// GitHub-Suche nach neuen Repositories (Research R7): <c>search/repositories?q=&lt;Value&gt; created:&gt;DATUM&amp;sort=stars</c>,
/// 30 Treffer, Wert = Sterne. Cursor <c>{"since":"yyyy-MM-dd"}</c> = Tag des letzten Abrufs; ohne Cursor 7 Tage zurück.
/// Bereits gemeldete Repositories fängt die Eindeutigkeit der Fundstücke ab.
/// </summary>
public sealed class GitHubSource : ISource
{
    /// <summary>Basisadresse der Suche.</summary>
    public const string Endpoint = "https://api.github.com/search/repositories";

    private static readonly TimeSpan FirstWindow = TimeSpan.FromDays(7);

    private readonly HttpClient _http;
    private readonly TimeProvider _time;
    private readonly Func<CancellationToken, Task<string?>> _token;

    /// <summary>Erzeugt die Quelle; <paramref name="token"/> liefert den optionalen GitHub-Token (DPAPI) oder null.</summary>
    public GitHubSource(HttpClient http, TimeProvider time, Func<CancellationToken, Task<string?>>? token = null)
    {
        _http = http;
        _time = time;
        _token = token ?? (_ => Task.FromResult<string?>(null));
    }

    /// <inheritdoc />
    public IReadOnlyCollection<SourceType> Types { get; } = [SourceType.GithubSearch];

    /// <inheritdoc />
    public async Task<SourceFetchResult> FetchAsync(Source source, CancellationToken cancellationToken = default)
    {
        var now = _time.GetUtcNow();
        var since = ReadSince(source.Cursor) ?? DateOnly.FromDateTime((now - FirstWindow).UtcDateTime);

        using var request = new HttpRequestMessage(HttpMethod.Get, BuildUrl(source.Value, since));
        request.Headers.UserAgent.Add(new ProductInfoHeaderValue("Mitschnitt", "1.0"));
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));
        if (await _token(cancellationToken).ConfigureAwait(false) is { Length: > 0 } token)
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        }

        using var response = await _http.SendAsync(request, cancellationToken).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
        var json = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
        var items = JsonNode.Parse(json)?["items"]?.AsArray() ?? [];

        var findings = new List<Finding>();
        foreach (var item in items.OfType<JsonObject>())
        {
            var name = Str(item["full_name"]);
            var url = Str(item["html_url"]);
            if (name is null || url is null)
            {
                continue;
            }

            var created = Str(item["created_at"]);
            findings.Add(DirectFinding.Create(
                source,
                name,
                url,
                name,
                SourceText.Clean(Str(item["description"])),
                Str(item["owner"]?["login"]),
                created is not null && DateTimeOffset.TryParse(created, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var c)
                    ? c.ToUniversalTime()
                    : null,
                item["stargazers_count"]?.GetValue<long>(),
                now));
        }

        var cursor = new JsonObject { ["since"] = DateOnly.FromDateTime(now.UtcDateTime).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) };
        return new SourceFetchResult(findings, cursor.ToJsonString());
    }

    /// <summary>Such-URL für die Anfrage <paramref name="query"/> mit Repositories nach <paramref name="since"/>.</summary>
    public static Uri BuildUrl(string query, DateOnly since)
    {
        var q = Uri.EscapeDataString($"{query.Trim()} created:>{since.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}");
        return new Uri($"{Endpoint}?q={q}&sort=stars&order=desc&per_page=30");
    }

    private static DateOnly? ReadSince(string? cursor)
    {
        if (string.IsNullOrWhiteSpace(cursor))
        {
            return null;
        }

        try
        {
            var raw = JsonNode.Parse(cursor)?["since"]?.GetValue<string>();
            return DateOnly.TryParseExact(raw, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d) ? d : null;
        }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException or FormatException)
        {
            return null;
        }
    }

    private static string? Str(JsonNode? node) =>
        node is JsonValue value && value.TryGetValue<string>(out var s) && !string.IsNullOrWhiteSpace(s) ? s : null;
}
