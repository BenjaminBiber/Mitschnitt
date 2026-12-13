using NAudio.Wave;

namespace Mitschnitt.Core.Speech;

/// <summary>
/// Verkettet MP3-Abschnitte frameweise mit NAudio (Research R8, kein ffmpeg). ID3-Tags und Fremddaten
/// zwischen den Frames werden verworfen; alle Abschnitte stammen aus demselben Ausgabeformat.
/// </summary>
public static class Mp3Concatenator
{
    /// <summary>Schreibt die Frames aller Abschnitte nacheinander in <paramref name="output"/>.</summary>
    public static void Concatenate(IEnumerable<Stream> parts, Stream output)
    {
        foreach (var part in parts)
        {
            Mp3Frame? frame;
            while ((frame = Mp3Frame.LoadFromStream(part)) is not null)
            {
                if (frame.RawData is { } raw)
                    output.Write(raw, 0, raw.Length);
            }
        }
    }

    /// <summary>Verkettet Abschnitte im Speicher.</summary>
    public static byte[] Concatenate(IEnumerable<byte[]> parts)
    {
        using var output = new MemoryStream();
        Concatenate(parts.Select(p => (Stream)new MemoryStream(p, writable: false)), output);
        return output.ToArray();
    }
}
