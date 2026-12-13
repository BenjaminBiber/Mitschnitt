using Mitschnitt.Core.Storage.Repositories;

namespace Mitschnitt.Core.Sources;

/// <summary>RSS- oder Atom-Feed (Research R7); <see cref="Source.Value"/> ist die Feed-URL, Cursor <c>{since, seen[200]}</c>.</summary>
public sealed class FeedSource : ISource
{
    private readonly HttpClient _http;
    private readonly TimeProvider _time;

    /// <summary>Erzeugt die Quelle.</summary>
    public FeedSource(HttpClient http, TimeProvider time)
    {
        _http = http;
        _time = time;
    }

    /// <inheritdoc />
    public IReadOnlyCollection<SourceType> Types { get; } = [SourceType.Feed];

    /// <inheritdoc />
    public Task<SourceFetchResult> FetchAsync(Source source, CancellationToken cancellationToken = default) =>
        FetchFeedAsync(_http, _time, source, new Uri(source.Value), cancellationToken);

    /// <summary>Lädt einen Feed und liefert die neuen Einträge als Fundstücke.</summary>
    internal static async Task<SourceFetchResult> FetchFeedAsync(
        HttpClient http, TimeProvider time, Source source, Uri feedUrl, CancellationToken cancellationToken)
    {
        var xml = await http.GetStringAsync(feedUrl, cancellationToken).ConfigureAwait(false);
        var (fresh, cursor) = FeedReader.SelectNew(FeedReader.Parse(xml, feedUrl), SeenCursor.Parse(source.Cursor));
        var now = time.GetUtcNow();
        var findings = fresh
            .Select(e => DirectFinding.Create(source, e.Id, e.Url, e.Title, e.Text, e.Author, e.Published, null, now))
            .ToList();
        return new SourceFetchResult(findings, cursor.ToJson());
    }
}
