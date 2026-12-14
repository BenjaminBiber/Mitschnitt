using NAudio.Wave;

namespace Mitschnitt.Core.Speech;

/// <summary>
/// Erkennt Kopf-Frames ohne Audio: LAME/Xing (<c>Xing</c>, <c>Info</c>) direkt nach der Seiteninfo und Fraunhofer
/// (<c>VBRI</c>) an Byte 36. Sie beschreiben Länge und Sprungtabelle nur des eigenen Abschnitts (research.md › R8, Issue #6).
/// </summary>
public static class Mp3HeaderFrame
{
    private const int VbriOffset = 36;

    /// <summary>true, wenn <paramref name="frame"/> ein Xing-/Info-/VBRI-Kopf ist.</summary>
    public static bool IsHeader(Mp3Frame frame)
    {
        ArgumentNullException.ThrowIfNull(frame);
        if (frame.RawData is not { } raw)
        {
            return false;
        }

        var mono = frame.ChannelMode == ChannelMode.Mono;
        var sideInfo = frame.MpegVersion == MpegVersion.Version1 ? (mono ? 17 : 32) : (mono ? 9 : 17);
        var offset = 4 + (frame.CrcPresent ? 2 : 0) + sideInfo;
        return Has(raw, offset, "Xing"u8) || Has(raw, offset, "Info"u8) || Has(raw, VbriOffset, "VBRI"u8);
    }

    private static bool Has(byte[] raw, int offset, ReadOnlySpan<byte> tag) =>
        raw.Length >= offset + tag.Length && raw.AsSpan(offset, tag.Length).SequenceEqual(tag);
}
