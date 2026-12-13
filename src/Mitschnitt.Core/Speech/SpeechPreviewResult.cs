namespace Mitschnitt.Core.Speech;

/// <summary>Antwort auf <c>speech.preview</c>: Adresse der Hörprobe, Dienst (<c>elevenlabs</c>/<c>windows</c>) und verbrauchte Credits.</summary>
public sealed record SpeechPreviewResult(string AudioUrl, string Provider, double Credits);
