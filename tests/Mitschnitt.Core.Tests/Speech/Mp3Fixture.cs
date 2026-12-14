namespace Mitschnitt.Core.Tests.Speech;

/// <summary>Erzeugt gültige MPEG-1-Layer-III-Frames (128 kbit/s, 44,1 kHz, 417 Bytes) mit Füllbyte als Kennung.</summary>
public static class Mp3Fixture
{
    public const int FrameLength = 417;

    public static byte[] Frames(int count, byte fill)
    {
        var data = new byte[count * FrameLength];
        for (var f = 0; f < count; f++)
        {
            var offset = f * FrameLength;
            Array.Fill(data, fill, offset + 4, FrameLength - 4);
            data[offset] = 0xFF;
            data[offset + 1] = 0xFB;
            data[offset + 2] = 0x90;
            data[offset + 3] = 0x00;
        }

        return data;
    }

    /// <summary>
    /// Kopf-Frame wie ihn LAME (<c>Info</c>/<c>Xing</c>) oder Fraunhofer (<c>VBRI</c>) vor die Audioframes schreibt:
    /// gültiger Frame-Header, Seiteninfo aus Nullen, Kennung an der Stelle nach der Seiteninfo (VBRI fest an 36).
    /// </summary>
    public static byte[] HeaderFrame(string tag = "Info", bool mono = false)
    {
        var data = new byte[FrameLength];
        data[0] = 0xFF;
        data[1] = 0xFB;
        data[2] = 0x90;
        data[3] = mono ? (byte)0xC0 : (byte)0x00;
        var offset = tag == "VBRI" ? 36 : 4 + (mono ? 17 : 32);
        for (var i = 0; i < 4; i++)
            data[offset + i] = (byte)tag[i];
        return data;
    }

    public static byte[] WithId3(byte[] frames)
    {
        byte[] tag = [(byte)'I', (byte)'D', (byte)'3', 4, 0, 0, 0, 0, 0, 10, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10];
        return [.. tag, .. frames];
    }
}
