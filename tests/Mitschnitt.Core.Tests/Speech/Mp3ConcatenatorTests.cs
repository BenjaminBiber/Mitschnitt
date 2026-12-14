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

    // Issue #6: Der Info-Kopf von Abschnitt 1 beschrieb sonst die ganze Datei; Chromium sprang beim Spulen in Abschnitt 1 zurück.
    [Theory]
    [InlineData("Info", false)]
    [InlineData("Xing", false)]
    [InlineData("Info", true)]
    [InlineData("VBRI", false)]
    public void Verwirft_Kopf_Frames_der_Abschnitte(string tag, bool mono)
    {
        var first = Mp3Fixture.Frames(3, 0x11);
        var second = Mp3Fixture.Frames(2, 0x22);
        var header = Mp3Fixture.HeaderFrame(tag, mono);

        var result = Mp3Concatenator.Concatenate([Mp3Fixture.WithId3([.. header, .. first]), [.. header, .. second]]);

        Assert.Equal([.. first, .. second], result);
    }

    [Fact]
    public void Erkennt_Kopf_Frames_nur_an_ihrer_Stelle()
    {
        var audio = Mp3Fixture.Frames(1, 0x11);
        "Info"u8.CopyTo(audio.AsSpan(100));

        Assert.Equal(audio, Mp3Concatenator.Concatenate([audio]));
    }

    [Fact]
    public void Leere_Abschnitte_ergeben_leere_Datei()
    {
        Assert.Empty(Mp3Concatenator.Concatenate([[], []]));
    }
}
