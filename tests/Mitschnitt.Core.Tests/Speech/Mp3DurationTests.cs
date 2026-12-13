using Mitschnitt.Core.Speech;

namespace Mitschnitt.Core.Tests.Speech;

public sealed class Mp3DurationTests
{
    [Fact]
    public void SumsFrameDurations()
    {
        // 1.152 Samples je Frame bei 44,1 kHz: 115 Frames ≈ 3,004 s.
        Assert.Equal(3, Mp3Duration.Seconds(Mp3Fixture.Frames(115, 0x01)));
        Assert.Equal(3, Mp3Duration.Seconds(Mp3Fixture.WithId3(Mp3Fixture.Frames(115, 0x01))));
        Assert.Equal(0, Mp3Duration.Seconds([]));
    }
}
