using System.Net.Http.Headers;
using System.Text;
using System.Text.Json.Nodes;
using Mitschnitt.Core.Abstractions;
using Mitschnitt.Core.Storage.Repositories;

namespace Mitschnitt.Core.Sources;

/// <summary>
/// Reddit über die offizielle API (research.md › R5): OAuth <c>client_credentials</c>, dann
/// <c>oauth.reddit.com/r/&lt;name&gt;/top?t=week</c>. Nur aktiv, wenn Client-ID und -Secret hinterlegt sind.
/// </summary>
public sealed class RedditApiSource
{
    /// <summary>Dienstname der Client-ID im <see cref="ISecretStore"/>.</summary>
    public const string ClientIdService = "reddit-client-id";

    /// <summary>Dienstname des Client-Secrets im <see cref="ISecretStore"/>.</summary>
    public const string ClientSecretService = "reddit-client-secret";

    /// <summary>Beiträge je Subreddit.</summary>
    public const int Limit = 25;

    private const int MaxTextLength = 4000;
    private const string UserAgent = "Mitschnitt/1.0 (Windows; private podcast app)";
    private static readonly Uri TokenUri = new("https://www.reddit.com/api/v1/access_token");

    private readonly HttpClient _http;
    private readonly ISecretStore _secrets;
    private readonly TimeProvider _time;
    private string? _accessToken;
    private DateTimeOffset _accessTokenExpires;

    /// <summary>Erzeugt die Quelle.</summary>
    public RedditApiSource(HttpClient http, ISecretStore secrets, TimeProvider time)
    {
        _http = http;
        _secrets = secrets;
        _time = time;
    }

    /// <summary>Ob Zugangsdaten hinterlegt sind; sonst gilt für Reddit die Websuche.</summary>
    public bool IsConfigured => _secrets.Has(ClientIdService) && _secrets.Has(ClientSecretService);

    /// <summary>Ruft die Top-Beiträge der Woche des Subreddits ab.</summary>
    public async Task<ApiFetchResult> FetchAsync(Source source, CancellationToken cancellationToken = default)
    {
        if (source.Type != SourceType.Reddit)
            throw new ArgumentException($"Keine Reddit-Quelle: {source.Type}", nameof(source));

        var token = await AccessTokenAsync(cancellationToken).ConfigureAwait(false);
        if (token is null)
            return ApiFetchResult.Skipped(source.Cursor, "Reddit-API: kein gültiger Zugang.");

        var name = source.Value.Trim().TrimStart('/');
        if (name.StartsWith("r/", StringComparison.OrdinalIgnoreCase))
            name = name[2..];
        using var request = new HttpRequestMessage(HttpMethod.Get,
            $"https://oauth.reddit.com/r/{Uri.EscapeDataString(name)}/top?t=week&limit={Limit}&raw_json=1");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        request.Headers.UserAgent.ParseAdd(UserAgent);
        using var response = await _http.SendAsync(request, cancellationToken).ConfigureAwait(false);
        if (!response.IsSuccessStatusCode)
        {
            if (response.StatusCode == System.Net.HttpStatusCode.Unauthorized)
                _accessToken = null;
            return ApiFetchResult.Skipped(source.Cursor, $"Reddit-API: HTTP {(int)response.StatusCode}.");
        }

        var body = JsonNode.Parse(await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false));
        var findings = (body?["data"]?["children"] as JsonArray ?? [])
            .Select(child => child?["data"] as JsonObject)
            .OfType<JsonObject>()
            .Where(post => post["stickied"]?.GetValue<bool>() != true && post["id"] is not null)
            .Select(post => ToFinding(source, post))
            .ToList();
        return new ApiFetchResult(findings, source.Cursor);
    }

    private async Task<string?> AccessTokenAsync(CancellationToken cancellationToken)
    {
        if (_accessToken is not null && _time.GetUtcNow() < _accessTokenExpires)
            return _accessToken;

        var clientId = _secrets.Get(ClientIdService);
        var clientSecret = _secrets.Get(ClientSecretService);
        if (string.IsNullOrEmpty(clientId) || string.IsNullOrEmpty(clientSecret))
            return null;

        using var request = new HttpRequestMessage(HttpMethod.Post, TokenUri)
        {
            Content = new FormUrlEncodedContent([new KeyValuePair<string, string>("grant_type", "client_credentials")]),
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Basic",
            Convert.ToBase64String(Encoding.UTF8.GetBytes($"{clientId}:{clientSecret}")));
        request.Headers.UserAgent.ParseAdd(UserAgent);
        using var response = await _http.SendAsync(request, cancellationToken).ConfigureAwait(false);
        if (!response.IsSuccessStatusCode)
            return null;

        var body = JsonNode.Parse(await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false));
        _accessToken = body?["access_token"]?.GetValue<string>();
        var seconds = body?["expires_in"]?.GetValue<double>() ?? 3600;
        _accessTokenExpires = _time.GetUtcNow().AddSeconds(seconds - 60);
        return _accessToken;
    }

    private Finding ToFinding(Source source, JsonObject post)
    {
        var permalink = post["permalink"]?.GetValue<string>() ?? string.Empty;
        var title = post["title"]?.GetValue<string>() ?? string.Empty;
        var selfText = post["selftext"]?.GetValue<string>() ?? string.Empty;
        var link = post["url"]?.GetValue<string>();
        var isSelf = post["is_self"]?.GetValue<bool>() ?? true;
        var text = isSelf || string.IsNullOrEmpty(link) ? selfText : $"{link}\n\n{selfText}".TrimEnd();
        var created = post["created_utc"]?.GetValue<double>();

        return new Finding
        {
            SourceId = source.Id,
            ExternalId = post["id"]!.GetValue<string>(),
            Url = "https://www.reddit.com" + permalink,
            Title = title,
            Text = text.Length > MaxTextLength ? text[..MaxTextLength] : text,
            Author = post["author"]?.GetValue<string>(),
            PublishedAt = created is null ? null : DateTimeOffset.FromUnixTimeSeconds((long)created.Value),
            Engagement = post["score"]?.GetValue<long>(),
            FetchPath = FetchPath.RedditApi,
            FirstSeenAt = _time.GetUtcNow(),
        };
    }
}
