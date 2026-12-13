namespace Mitschnitt.Core.Speech;

/// <summary>Vertonter Abschnitt: MP3-Daten und verbrauchte Credits (0 bei lokalen Stimmen).</summary>
public sealed record SpeechChunkResult(byte[] Mp3, double Credits);
