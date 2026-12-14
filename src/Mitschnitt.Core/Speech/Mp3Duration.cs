using NAudio.Wave;

namespace Mitschnitt.Core.Speech;

/// <summary>Spieldauer einer MP3 aus ihren Frames, ohne sie zu dekodieren; Kopf-Frames (<see cref="Mp3HeaderFrame"/>) zählen nicht.</summary>
public static class Mp3Duration
{
    /// <summary>Dauer in ganzen Sekunden (gerundet); 0 ohne gültige Frames.</summary>
    public static int Seconds(byte[] mp3) => (int)Math.Round(Exact(mp3), MidpointRounding.AwayFromZero);

    /// <summary>Dauer in Sekunden.</summary>
    public static double Exact(byte[] mp3)
    {
        ArgumentNullException.ThrowIfNull(mp3);
        using var stream = new MemoryStream(mp3, writable: false);
        double seconds = 0;
        Mp3Frame? frame;
        while ((frame = Mp3Frame.LoadFromStream(stream)) is not null)
        {
            if (frame.SampleRate > 0 && !Mp3HeaderFrame.IsHeader(frame))
                seconds += (double)frame.SampleCount / frame.SampleRate;
        }

        return seconds;
    }
}
