using Mitschnitt.Core.Speech;
using Mitschnitt.Core.Tests.Speech;

namespace Mitschnitt.Core.Tests.Fakes;

/// <summary>Liefert je Abschnitt zwei MP3-Frames mit <paramref name="fill"/> als Kennung; ab <see cref="FailFromCall"/> eine Ausnahme.</summary>
public sealed class FakeSynthesizer(byte fill, double credits) : ISpeechSynthesizer
{
    public List<IReadOnlyList<DialogueTurn>> Chunks { get; } = [];

    /// <summary>1-basierter Aufruf, ab dem <see cref="Failure"/> geworfen wird; null = nie.</summary>
    public int? FailFromCall { get; set; }

    public Exception Failure { get; set; } = new HttpRequestException("kaputt");

    /// <summary>Bricht beim Aufruf <see cref="CancelOnCall"/> über <see cref="Cancellation"/> ab, wie ein App-Ende.</summary>
    public int? CancelOnCall { get; set; }

    public CancellationTokenSource? Cancellation { get; set; }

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

        return Task.FromResult(new SpeechChunkResult(Mp3Fixture.Frames(2, fill), credits));
    }
}
