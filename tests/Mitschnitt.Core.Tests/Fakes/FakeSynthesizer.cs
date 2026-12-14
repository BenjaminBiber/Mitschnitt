using Mitschnitt.Core.Speech;
using Mitschnitt.Core.Tests.Speech;

namespace Mitschnitt.Core.Tests.Fakes;

/// <summary>
/// Liefert je Abschnitt einen Info-Kopf-Frame wie LAME und zwei MP3-Frames mit <paramref name="fill"/> als Kennung (mit
/// <see cref="FillFromText"/> das erste Zeichen des Abschnitts); ab <see cref="FailFromCall"/> eine Ausnahme.
/// </summary>
public sealed class FakeSynthesizer(byte fill, double credits) : ISpeechSynthesizer
{
    public List<IReadOnlyList<DialogueTurn>> Chunks { get; } = [];

    /// <summary>1-basierter Aufruf, ab dem <see cref="Failure"/> geworfen wird; null = nie.</summary>
    public int? FailFromCall { get; set; }

    public Exception Failure { get; set; } = new HttpRequestException("kaputt");

    /// <summary>Bricht beim Aufruf <see cref="CancelOnCall"/> über <see cref="Cancellation"/> ab, wie ein App-Ende.</summary>
    public int? CancelOnCall { get; set; }

    public CancellationTokenSource? Cancellation { get; set; }

    /// <summary>Kennung der Frames ist das erste Zeichen des Abschnitts, damit sich Abschnitte in der Folge wiederfinden lassen.</summary>
    public bool FillFromText { get; set; }

    public Task<SpeechChunkResult> SynthesizeAsync(IReadOnlyList<DialogueTurn> chunk, long? runId = null, CancellationToken cancellationToken = default)
    {
        Chunks.Add(chunk);
        if (Chunks.Count == CancelOnCall)
        {
            Cancellation!.Cancel();
            cancellationToken.ThrowIfCancellationRequested();
        }

        if (FailFromCall is { } from && Chunks.Count >= from)
        {
            throw Failure;
        }

        var mark = FillFromText ? (byte)chunk[0].Text[0] : fill;
        return Task.FromResult(new SpeechChunkResult([.. Mp3Fixture.HeaderFrame(), .. Mp3Fixture.Frames(2, mark)], credits));
    }
}
