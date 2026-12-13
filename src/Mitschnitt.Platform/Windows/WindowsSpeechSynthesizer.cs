using System.IO;
using NAudio.Wave;
using Mitschnitt.Core.Abstractions;
using Mitschnitt.Core.Speech;
using Windows.Media.SpeechSynthesis;
using WinRtSynthesizer = Windows.Media.SpeechSynthesis.SpeechSynthesizer;

namespace Mitschnitt.Platform.Windows;

/// <summary>
/// Ersatzstimme über WinRT <c>Windows.Media.SpeechSynthesis</c> (Research R9): Sprecher A und B bekommen je eine
/// deutsche Stimme, falls zwei installiert sind, sonst dieselbe. Regiehinweise werden nicht gesprochen.
/// Das WAV aller Redebeiträge wird zusammengefügt und mit <see cref="IAudioEncoder"/> zu MP3 kodiert; Credits fallen nicht an.
/// </summary>
public sealed class WindowsSpeechSynthesizer(IAudioEncoder encoder) : ISpeechSynthesizer
{
    /// <summary>Installierte deutsche Stimmen, die Standardstimme zuerst, falls sie deutsch ist.</summary>
    public static IReadOnlyList<VoiceInformation> GermanVoices()
    {
        var voices = WinRtSynthesizer.AllVoices
            .Where(v => v.Language.StartsWith("de", StringComparison.OrdinalIgnoreCase))
            .ToList();
        var preferred = WinRtSynthesizer.DefaultVoice;
        return voices.OrderBy(v => v.Id == preferred.Id ? 0 : 1).ToList();
    }

    /// <summary>Ob mindestens eine deutsche Stimme installiert ist.</summary>
    public static bool IsAvailable => GermanVoices().Count > 0;

    /// <inheritdoc />
    public async Task<SpeechChunkResult> SynthesizeAsync(IReadOnlyList<DialogueTurn> chunk, long? runId = null, CancellationToken cancellationToken = default)
    {
        var voices = GermanVoices();
        if (voices.Count == 0)
            throw new InvalidOperationException("Keine deutsche Windows-Stimme installiert.");
        var voiceA = voices[0];
        var voiceB = voices.Count > 1 ? voices[1] : voices[0];

        using var synthesizer = new WinRtSynthesizer();
        var parts = new List<byte[]>();
        foreach (var turn in chunk)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var text = StageDirections.Strip(turn.Text);
            if (text.Length == 0)
                continue;
            synthesizer.Voice = turn.Speaker == DialogueSpeaker.A ? voiceA : voiceB;
            using var stream = await synthesizer.SynthesizeTextToStreamAsync(text).AsTask(cancellationToken).ConfigureAwait(false);
            using var input = stream.AsStreamForRead();
            using var buffer = new MemoryStream();
            await input.CopyToAsync(buffer, cancellationToken).ConfigureAwait(false);
            parts.Add(buffer.ToArray());
        }

        if (parts.Count == 0)
            return new SpeechChunkResult([], 0);
        return new SpeechChunkResult(encoder.EncodeWavToMp3(ConcatenateWav(parts)), 0);
    }

    /// <summary>Fügt WAV-Abschnitte gleichen Formats zu einer WAV-Datei zusammen.</summary>
    internal static byte[] ConcatenateWav(IReadOnlyList<byte[]> parts)
    {
        using var output = new MemoryStream();
        WaveFileWriter? writer = null;
        try
        {
            foreach (var part in parts)
            {
                using var reader = new WaveFileReader(new MemoryStream(part, writable: false));
                writer ??= new WaveFileWriter(output, reader.WaveFormat);
                if (!reader.WaveFormat.Equals(writer.WaveFormat))
                    throw new InvalidOperationException("Die Windows-Stimmen liefern unterschiedliche Audioformate.");
                reader.CopyTo(writer);
            }
        }
        finally
        {
            writer?.Dispose();
        }
        return output.ToArray();
    }
}
