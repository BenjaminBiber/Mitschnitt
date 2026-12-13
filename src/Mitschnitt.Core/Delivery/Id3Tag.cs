using System.Text;

namespace Mitschnitt.Core.Delivery;

/// <summary>Schreibt einen ID3v2.3-Tag mit Titel (<c>TIT2</c>) und Interpret (<c>TPE1</c>) vor die MP3-Frames.</summary>
public static class Id3Tag
{
    /// <summary>Interpret im Tag.</summary>
    public const string Artist = "Mitschnitt";

    /// <summary>MP3 mit neuem Tag; ein vorhandener ID3v2-Tag am Anfang wird ersetzt.</summary>
    public static byte[] WithTitle(byte[] mp3, string title)
    {
        ArgumentNullException.ThrowIfNull(mp3);
        ArgumentNullException.ThrowIfNull(title);
        var frames = Frame("TIT2", title).Concat(Frame("TPE1", Artist)).ToArray();
        var size = frames.Length;
        byte[] header =
        [
            (byte)'I', (byte)'D', (byte)'3', 3, 0, 0,
            (byte)((size >> 21) & 0x7F), (byte)((size >> 14) & 0x7F), (byte)((size >> 7) & 0x7F), (byte)(size & 0x7F),
        ];
        return [.. header, .. frames, .. mp3.AsSpan(ExistingTagLength(mp3))];
    }

    /// <summary>Titel aus einem ID3v2.3-Tag, den <see cref="WithTitle"/> geschrieben hat; sonst null.</summary>
    public static string? ReadTitle(byte[] mp3)
    {
        ArgumentNullException.ThrowIfNull(mp3);
        var end = ExistingTagLength(mp3);
        var position = 10;
        while (position + 10 <= end)
        {
            var id = Encoding.ASCII.GetString(mp3, position, 4);
            var length = (mp3[position + 4] << 24) | (mp3[position + 5] << 16) | (mp3[position + 6] << 8) | mp3[position + 7];
            if (length <= 0 || position + 10 + length > end)
            {
                return null;
            }

            if (id == "TIT2" && mp3[position + 10] == 1)
            {
                return Encoding.Unicode.GetString(mp3, position + 13, length - 3).TrimEnd('\0');
            }

            position += 10 + length;
        }

        return null;
    }

    private static int ExistingTagLength(byte[] mp3)
    {
        if (mp3.Length < 10 || mp3[0] != 'I' || mp3[1] != 'D' || mp3[2] != '3')
        {
            return 0;
        }

        var size = (mp3[6] << 21) | (mp3[7] << 14) | (mp3[8] << 7) | mp3[9];
        var footer = (mp3[5] & 0x10) != 0 ? 10 : 0;
        return Math.Min(mp3.Length, 10 + size + footer);
    }

    // Textrahmen in UTF-16 mit BOM (Kodierung 1), damit Umlaute und Gedankenstriche erhalten bleiben.
    private static byte[] Frame(string id, string text)
    {
        var content = new List<byte> { 1 };
        content.AddRange(Encoding.Unicode.GetPreamble());
        content.AddRange(Encoding.Unicode.GetBytes(text));
        content.AddRange([0, 0]);
        var size = content.Count;
        return [.. Encoding.ASCII.GetBytes(id), (byte)(size >> 24), (byte)(size >> 16), (byte)(size >> 8), (byte)size, 0, 0, .. content];
    }
}
