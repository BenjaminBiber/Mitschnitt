using Mitschnitt.Core.Speech;

namespace Mitschnitt.Core.Tests.Speech;

public sealed class Mp3ConcatenatorTests
{
    [Fact]
    public void Verkettet_Frames_in_Reihenfolge()
    {
        var first = Mp3Fixture.Frames(3, 0x11);
        var second = Mp3Fixture.Frames(2, 0x22);

        var result = Mp3Concatenator.Concatenate([first, second]);

        Assert.Equal([.. first, .. second], result);
    }

    [Fact]
    public void Verwirft_ID3_Tags_der_Abschnitte()
    {
        var first = Mp3Fixture.Frames(1, 0x11);
        var second = Mp3Fixture.Frames(1, 0x22);

        var result = Mp3Concatenator.Concatenate([Mp3Fixture.WithId3(first), Mp3Fixture.WithId3(second)]);

        Assert.Equal(2 * Mp3Fixture.FrameLength, result.Length);
        Assert.Equal([.. first, .. second], result);
    }

    [Fact]
    public void Leere_Abschnitte_ergeben_leere_Datei()
    {
        Assert.Empty(Mp3Concatenator.Concatenate([[], []]));
    }
}
