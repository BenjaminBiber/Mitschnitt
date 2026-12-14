using Mitschnitt.Core.Storage.Repositories;

namespace Mitschnitt.Core.Sources;

/// <summary>
/// RSS- oder Atom-Feed (Research R7); <see cref="Source.Value"/> ist die Feed-URL, Cursor <c>{since, seen[200]}</c>.
/// Bei einem privaten Feed (<see cref="PrivateFeed"/>) ist der Wert nur ein Verweis; die Adresse kommt aus dem
/// Schlüsselspeicher, und jede Fehlermeldung wird ohne sie weitergegeben.
/// </summary>
public sealed class FeedSource : ISource
{
    private readonly HttpClient _http;
    private readonly TimeProvider _time;
    private readonly Func<string, string?> _secret;

    /// <summary>Erzeugt die Quelle; <paramref name="secret"/> liest einen Wert aus dem Schlüsselspeicher (private Feeds).</summary>
    public FeedSource(HttpClient http, TimeProvider time, Func<string, string?>? secret = null)
    {
        _http = http;
        _time = time;
        _secret = secret ?? (_ => null);
    }

    /// <inheritdoc />
    public IReadOnlyCollection<SourceType> Types { get; } = [SourceType.Feed];

    /// <inheritdoc />
    public Task<SourceFetchResult> FetchAsync(Source source, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(source);
        return PrivateFeed.IsReference(source.Value)
            ? FetchPrivateAsync(source, cancellationToken)
            : FetchFeedAsync(_http, _time, source, new Uri(source.Value), cancellationToken);
    }

    private async Task<SourceFetchResult> FetchPrivateAsync(Source source, CancellationToken cancellationToken)
    {
        var url = _secret(PrivateFeed.SecretService(source.Value));
        if (string.IsNullOrWhiteSpace(url) || !Uri.TryCreate(url, UriKind.Absolute, out var feedUrl))
        {
            throw new InvalidOperationException(PrivateFeed.MissingMessage);
        }

        try
        {
            return await FetchFeedAsync(_http, _time, source, feedUrl, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            // Ohne innere Ausnahme: deren Text oder Daten könnten die Adresse enthalten.
            throw new HttpRequestException(PrivateFeed.Redact(ex.Message, url), null, (ex as HttpRequestException)?.StatusCode);
        }
    }

    /// <summary>Lädt einen Feed und liefert die neuen Einträge als Fundstücke.</summary>
    internal static async Task<SourceFetchResult> FetchFeedAsync(
        HttpClient http, TimeProvider time, Source source, Uri feedUrl, CancellationToken cancellationToken)
    {
        // Bytes statt Zeichenkette: den Zeichensatz liest FeedReader aus der XML-Deklaration (R7).
        var xml = await http.GetByteArrayAsync(feedUrl, cancellationToken).ConfigureAwait(false);
        var (fresh, cursor) = FeedReader.SelectNew(FeedReader.Parse(xml, feedUrl), SeenCursor.Parse(source.Cursor));
        var now = time.GetUtcNow();
        var findings = fresh
            .Select(e => DirectFinding.Create(source, e.Id, e.Url, e.Title, e.Text, e.Author, e.Published, null, now))
            .ToList();
        return new SourceFetchResult(findings, cursor.ToJson());
    }
}
