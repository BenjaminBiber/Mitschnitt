namespace Mitschnitt.Core.Abstractions;

/// <summary>Kodiert unkomprimiertes Audio zu MP3 (Research R9).</summary>
public interface IAudioEncoder
{
    /// <summary>Wandelt eine WAV-Datei im Speicher in MP3 um.</summary>
    byte[] EncodeWavToMp3(byte[] wav);
}
