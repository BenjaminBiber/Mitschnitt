using NAudio.Wave;

namespace Mitschnitt.Core.Speech;

/// <summary>Spieldauer einer MP3 aus ihren Frames, ohne sie zu dekodieren.</summary>
public static class Mp3Duration
{
    /// <summary>Dauer in ganzen Sekunden (gerundet); 0 ohne gültige Frames.</summary>
    public static int Seconds(byte[] mp3)
    {
        ArgumentNullException.ThrowIfNull(mp3);
        using var stream = new MemoryStream(mp3, writable: false);
        double seconds = 0;
        Mp3Frame? frame;
        while ((frame = Mp3Frame.LoadFromStream(stream, readData: false)) is not null)
        {
            if (frame.SampleRate > 0)
                seconds += (double)frame.SampleCount / frame.SampleRate;
        }

        return (int)Math.Round(seconds, MidpointRounding.AwayFromZero);
    }
}
