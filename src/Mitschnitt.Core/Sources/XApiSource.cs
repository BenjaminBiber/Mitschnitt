using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Mitschnitt.Core.Abstractions;
using Mitschnitt.Core.Settings;
using Mitschnitt.Core.Storage.Repositories;
using Mitschnitt.Core.Usage;

namespace Mitschnitt.Core.Sources;

/// <summary>
/// X-API v2 als Ersatz je X-Quelle (research.md › R6). Vor jedem Abruf werden die Kosten im
/// <see cref="UsageLedger"/> vorgemerkt; HTTP 402 schöpft das Monatslimit aus und sperrt die X-API bis Monatsende.
/// Eine Instanz gilt für genau einen Lauf, damit die Höchstmenge je Lauf greift.
/// </summary>
public sealed partial class XApiSource
{
    /// <summary>Dienstname des Bearer-Tokens im <see cref="ISecretStore"/>.</summary>
    public const string SecretService = "x";

    /// <summary>Kosten je gelesenem Post in USD.</summary>
    public const double CostPerPost = 0.005;

    /// <summary>Kosten je Nutzerabfrage in USD.</summary>
    public const double CostPerUserLookup = 0.010;

    private const int MaxTextLength = 4000;
    private static readonly Uri BaseUri = new("https://api.x.com/2/");

    private readonly HttpClient _http;
    private readonly ISecretStore _secrets;
    private readonly UsageLedger _ledger;
    private readonly XApiSettings _settings;
    private readonly TimeProvider _time;
    private readonly long? _runId;
    private int _postsThisRun;

    /// <summary>Erzeugt die Quelle für einen Lauf.</summary>
    public XApiSource(HttpClient http, ISecretStore secrets, UsageLedger ledger, XApiSettings settings, TimeProvider time, long? runId = null)
    {
        _http = http;
        _secrets = secrets;
        _ledger = ledger;
        _settings = settings;
        _time = time;
        _runId = runId;
    }

    /// <summary>Ob ein Bearer-Token hinterlegt ist.</summary>
    public bool IsConfigured => _secrets.Has(SecretService);

    /// <summary>Ruft neue Posts der X-Quelle (<c>X_ACCOUNT</c> oder <c>X_SEARCH</c>) ab.</summary>
    public async Task<ApiFetchResult> FetchAsync(Source source, CancellationToken cancellationToken = default)
    {
        if (source.Type is not (SourceType.XAccount or SourceType.XSearch))
            throw new ArgumentException($"Keine X-Quelle: {source.Type}", nameof(source));

        var token = _secrets.Get(SecretService);
        if (string.IsNullOrEmpty(token))
            return ApiFetchResult.Skipped(source.Cursor, "X-API: kein Zugang hinterlegt.");

        var maxPosts = Math.Min(_settings.MaxPostsPerSource, _settings.MaxPostsPerRun - _postsThisRun);
        if (maxPosts <= 0)
            return ApiFetchResult.Skipped(source.Cursor, "X-API: Höchstmenge je Lauf erreicht.");

        var cursor = XCursor.Parse(source.Cursor);
        try
        {
            if (source.Type == SourceType.XAccount && cursor.UserId is null)
            {
                var lookup = _ledger.Reserve(UsageService.XApi, CostPerUserLookup, _runId, $"X-Nutzer {source.Value}");
                if (lookup is null)
                    return ApiFetchResult.Skipped(source.Cursor, "X-API: Monatslimit reicht nicht.");

                var userId = await LookupUserAsync(source.Value, token, lookup, cancellationToken).ConfigureAwait(false);
                if (userId is null)
                    return ApiFetchResult.Skipped(source.Cursor, $"X-API: Account {source.Value} nicht gefunden.");
                cursor = cursor with { UserId = userId };
            }

            // X verlangt bei max_results mindestens 5 (Timeline) bzw. 10 (Suche); vorgemerkt wird, was abgerufen wird.
            var requested = Math.Max(maxPosts, source.Type == SourceType.XSearch ? 10 : 5);
            var reservation = _ledger.Reserve(UsageService.XApi, requested * CostPerPost, _runId, $"X-Posts {source.Value}");
            if (reservation is null)
                return ApiFetchResult.Skipped(cursor.ToJson(), "X-API: Monatslimit reicht nicht.");

            var url = source.Type == SourceType.XAccount
                ? $"users/{cursor.UserId}/tweets?max_results={requested}"
                : $"tweets/search/recent?query={Uri.EscapeDataString(source.Value)}&max_results={requested}";
            url += "&tweet.fields=created_at,public_metrics,entities,author_id&expansions=author_id&user.fields=username";
            if (cursor.SinceId is not null)
                url += "&since_id=" + cursor.SinceId;

            using var response = await SendAsync(url, token, cancellationToken).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
            {
                if (response.StatusCode == HttpStatusCode.PaymentRequired)
                    return Exhausted(reservation, cursor);
                _ledger.Release(reservation, $"HTTP {(int)response.StatusCode}");
                return ApiFetchResult.Skipped(cursor.ToJson(), $"X-API: HTTP {(int)response.StatusCode}.");
            }

            var body = JsonNode.Parse(await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false));
            var returned = (body?["data"] as JsonArray ?? []).OfType<JsonObject>().ToList();
            _ledger.Book(reservation, returned.Count * CostPerPost, $"X-Posts {source.Value}");
            var posts = returned.Take(maxPosts).ToList();
            _postsThisRun += returned.Count;

            var users = (body?["includes"]?["users"] as JsonArray ?? []).OfType<JsonObject>()
                .Where(u => u["id"] is not null && u["username"] is not null)
                .ToDictionary(u => u["id"]!.GetValue<string>(), u => u["username"]!.GetValue<string>());
            var findings = new List<Finding>();
            foreach (var post in posts)
                findings.Add(await ToFindingAsync(source, post, users, cancellationToken).ConfigureAwait(false));

            var newest = body?["meta"]?["newest_id"]?.GetValue<string>() ?? cursor.SinceId;
            return new ApiFetchResult(findings, (cursor with { SinceId = newest }).ToJson());
        }
        catch (XApiPaymentRequiredException ex)
        {
            return Exhausted(ex.Reservation, cursor);
        }
    }

    private async Task<string?> LookupUserAsync(string username, string token, UsageReservation reservation, CancellationToken cancellationToken)
    {
        using var response = await SendAsync($"users/by/username/{Uri.EscapeDataString(username.TrimStart('@'))}", token, cancellationToken)
            .ConfigureAwait(false);
        if (response.StatusCode == HttpStatusCode.PaymentRequired)
            throw new XApiPaymentRequiredException(reservation);
        if (!response.IsSuccessStatusCode)
        {
            _ledger.Release(reservation, $"HTTP {(int)response.StatusCode}");
            return null;
        }

        _ledger.Book(reservation, CostPerUserLookup, $"X-Nutzer {username}");
        var body = JsonNode.Parse(await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false));
        return body?["data"]?["id"]?.GetValue<string>();
    }

    private ApiFetchResult Exhausted(UsageReservation reservation, XCursor cursor)
    {
        // Guthaben leer: Vormerkung freigeben und den Rest des Monatslimits buchen, damit jede weitere
        // Vormerkung in diesem Monat scheitert. Der Zustand steht so allein im Verbrauchsbuch.
        _ledger.Release(reservation, "HTTP 402");
        var rest = _ledger.Remaining(UsageService.XApi);
        if (rest > 0 && _ledger.Reserve(UsageService.XApi, rest, _runId, "HTTP 402") is { } block)
            _ledger.Book(block, rest, "HTTP 402: Guthaben leer, X-API bis Monatsende aus");
        return ApiFetchResult.Skipped(cursor.ToJson(), "X-API: Guthaben leer (HTTP 402), bis Monatsende ausgeschaltet.");
    }

    private Task<HttpResponseMessage> SendAsync(string relative, string token, CancellationToken cancellationToken)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, new Uri(BaseUri, relative));
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return _http.SendAsync(request, cancellationToken);
    }

    private async Task<Finding> ToFindingAsync(Source source, JsonObject post, Dictionary<string, string> users, CancellationToken cancellationToken)
    {
        var id = post["id"]!.GetValue<string>();
        var text = post["text"]?.GetValue<string>() ?? string.Empty;
        text = await ExpandLinksAsync(text, post["entities"]?["urls"] as JsonArray, cancellationToken).ConfigureAwait(false);

        var authorId = post["author_id"]?.GetValue<string>();
        var author = authorId is not null && users.TryGetValue(authorId, out var name) ? name
            : source.Type == SourceType.XAccount ? source.Value.TrimStart('@') : null;
        var metrics = post["public_metrics"];
        long? engagement = metrics is null ? null
            : (metrics["like_count"]?.GetValue<long>() ?? 0) + (metrics["retweet_count"]?.GetValue<long>() ?? 0);
        DateTimeOffset? published = DateTimeOffset.TryParse(post["created_at"]?.GetValue<string>(), CultureInfo.InvariantCulture,
            DateTimeStyles.AssumeUniversal, out var at) ? at : null;

        return new Finding
        {
            SourceId = source.Id,
            ExternalId = id,
            Url = $"https://x.com/{author ?? "i"}/status/{id}",
            Title = Title(text),
            Text = text.Length > MaxTextLength ? text[..MaxTextLength] : text,
            Author = author,
            PublishedAt = published,
            Engagement = engagement,
            FetchPath = FetchPath.XApi,
            FirstSeenAt = _time.GetUtcNow(),
        };
    }

    /// <summary>
    /// Ersetzt t.co-Kurzlinks: zuerst über <c>entities.urls[].expanded_url</c>, übrige über die Weiterleitung von t.co.
    /// </summary>
    private async Task<string> ExpandLinksAsync(string text, JsonArray? entities, CancellationToken cancellationToken)
    {
        foreach (var entity in (entities ?? []).OfType<JsonObject>())
        {
            var shortUrl = entity["url"]?.GetValue<string>();
            var expanded = entity["unwound_url"]?.GetValue<string>() ?? entity["expanded_url"]?.GetValue<string>();
            if (!string.IsNullOrEmpty(shortUrl) && !string.IsNullOrEmpty(expanded))
                text = text.Replace(shortUrl, expanded, StringComparison.Ordinal);
        }

        foreach (var shortUrl in TcoRegex().Matches(text).Select(m => m.Value).Distinct().ToList())
        {
            if (await ResolveRedirectAsync(shortUrl, cancellationToken).ConfigureAwait(false) is { } target)
                text = text.Replace(shortUrl, target, StringComparison.Ordinal);
        }

        return text;
    }

    private async Task<string?> ResolveRedirectAsync(string shortUrl, CancellationToken cancellationToken)
    {
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Head, shortUrl);
            using var response = await _http.SendAsync(request, cancellationToken).ConfigureAwait(false);
            var location = response.Headers.Location;
            if (location is not null)
                return (location.IsAbsoluteUri ? location : new Uri(new Uri(shortUrl), location)).ToString();
            var final = response.RequestMessage?.RequestUri;
            return final is not null && !final.Host.Equals("t.co", StringComparison.OrdinalIgnoreCase) ? final.ToString() : null;
        }
        catch (HttpRequestException)
        {
            return null;
        }
    }

    private static string Title(string text)
    {
        var line = text.Split('\n', 2)[0].Trim();
        return line.Length > 120 ? line[..117] + "…" : line;
    }

    [GeneratedRegex(@"https?://t\.co/[A-Za-z0-9]+")]
    private static partial Regex TcoRegex();

    private sealed class XApiPaymentRequiredException(UsageReservation reservation) : Exception
    {
        public UsageReservation Reservation { get; } = reservation;
    }

    private sealed record XCursor(string? UserId, string? SinceId)
    {
        public static XCursor Parse(string? json)
        {
            if (string.IsNullOrWhiteSpace(json))
                return new XCursor(null, null);
            try
            {
                var node = JsonNode.Parse(json);
                return new XCursor(node?["userId"]?.GetValue<string>(), node?["sinceId"]?.GetValue<string>());
            }
            catch (JsonException)
            {
                return new XCursor(null, null);
            }
        }

        public string ToJson()
        {
            var json = new JsonObject();
            if (UserId is not null)
                json["userId"] = UserId;
            if (SinceId is not null)
                json["sinceId"] = SinceId;
            return json.ToJsonString();
        }
    }
}
