using Mitschnitt.Core.Storage.Repositories;

namespace Mitschnitt.Core.Sources;

/// <summary>
/// Öffentlicher Kanal-Feed von YouTube ohne API-Schlüssel (Research R7); <see cref="Source.Value"/> ist die Kanal-ID,
/// Kennung des Fundstücks die Video-ID, Text die Videobeschreibung.
/// </summary>
public sealed class YouTubeFeedSource : ISource
{
    private readonly HttpClient _http;
    private readonly TimeProvider _time;

    /// <summary>Erzeugt die Quelle.</summary>
    public YouTubeFeedSource(HttpClient http, TimeProvider time)
    {
        _http = http;
        _time = time;
    }

    /// <inheritdoc />
    public IReadOnlyCollection<SourceType> Types { get; } = [SourceType.YoutubeChannel];

    /// <summary>Adresse des Kanal-Feeds.</summary>
    public static Uri FeedUrl(string channelId) =>
        new($"https://www.youtube.com/feeds/videos.xml?channel_id={Uri.EscapeDataString(channelId.Trim())}");

    /// <inheritdoc />
    public Task<SourceFetchResult> FetchAsync(Source source, CancellationToken cancellationToken = default) =>
        FeedSource.FetchFeedAsync(_http, _time, source, FeedUrl(source.Value), cancellationToken);
}
