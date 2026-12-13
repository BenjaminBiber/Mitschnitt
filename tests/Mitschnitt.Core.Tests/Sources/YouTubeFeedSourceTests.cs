using Microsoft.Extensions.Time.Testing;
using Mitschnitt.Core.Sources;
using Mitschnitt.Core.Storage.Repositories;

namespace Mitschnitt.Core.Tests.Sources;

public class YouTubeFeedSourceTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 10, 6, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task Liefert_Videos_aus_dem_Kanal_Feed_und_schreibt_Cursor_fort()
    {
        var handler = FakeHttpHandler.WithFile("youtube-channel.xml");
        var source = new YouTubeFeedSource(handler.Client(), new FakeTimeProvider(Now));
        var channel = new Source { Id = 9, Type = SourceType.YoutubeChannel, Value = "UC123" };

        var result = await source.FetchAsync(channel, TestContext.Current.CancellationToken);

        Assert.Equal(new Uri("https://www.youtube.com/feeds/videos.xml?channel_id=UC123"), handler.Requests[0].RequestUri);
        Assert.Equal(2, result.Findings.Count);
        var video = result.Findings[0];
        Assert.Equal("vid002", video.ExternalId);
        Assert.Equal("https://www.youtube.com/watch?v=vid002", video.Url);
        Assert.Equal("Agents in practice", video.Title);
        Assert.Equal("We build an agent live.", video.Text);
        Assert.Equal("AI Channel", video.Author);
        Assert.Equal(new DateTimeOffset(2026, 12, 9, 15, 0, 0, TimeSpan.Zero), video.PublishedAt);
        Assert.Equal(FetchPath.Direct, video.FetchPath);

        var cursor = SeenCursor.Parse(result.Cursor)!;
        Assert.Equal(["vid002", "vid001"], cursor.Seen);

        var again = await source.FetchAsync(channel with { Cursor = result.Cursor }, TestContext.Current.CancellationToken);
        Assert.Empty(again.Findings);
    }
}
