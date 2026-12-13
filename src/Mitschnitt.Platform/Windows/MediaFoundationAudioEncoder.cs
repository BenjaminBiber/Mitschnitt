using System.IO;
using NAudio.MediaFoundation;
using NAudio.Wave;
using Mitschnitt.Core.Abstractions;

namespace Mitschnitt.Platform.Windows;

/// <summary>
/// Kodiert WAV mit dem MP3-Encoder von Media Foundation (NAudio, Research R9). Der Encoder nimmt nur 32/44,1/48 kHz an,
/// deshalb wird vorher auf 44,1 kHz 16 Bit umgerechnet – passend zum ElevenLabs-Format <c>mp3_44100_128</c>.
/// </summary>
public sealed class MediaFoundationAudioEncoder : IAudioEncoder
{
    private const int SampleRate = 44100;
    private const int BitRate = 128_000;

    static MediaFoundationAudioEncoder() => MediaFoundationApi.Startup();

    /// <inheritdoc />
    public byte[] EncodeWavToMp3(byte[] wav)
    {
        var path = Path.Combine(Path.GetTempPath(), $"mitschnitt-{Guid.NewGuid():N}.mp3");
        try
        {
            using (var reader = new WaveFileReader(new MemoryStream(wav, writable: false)))
            using (var resampler = new MediaFoundationResampler(reader, new WaveFormat(SampleRate, 16, reader.WaveFormat.Channels)))
            {
                MediaFoundationEncoder.EncodeToMp3(resampler, path, BitRate);
            }
            return File.ReadAllBytes(path);
        }
        finally
        {
            File.Delete(path);
        }
    }
}
