namespace Mitschnitt.Core.Speech;

/// <summary>Austauschbarer Sprachdienst; vertont einen Abschnitt des Dialogs (siehe <see cref="ScriptChunker"/>).</summary>
public interface ISpeechSynthesizer
{
    /// <summary>Vertont die Redebeiträge eines Abschnitts als MP3.</summary>
    Task<SpeechChunkResult> SynthesizeAsync(IReadOnlyList<DialogueTurn> chunk, long? runId = null, CancellationToken cancellationToken = default);
}
