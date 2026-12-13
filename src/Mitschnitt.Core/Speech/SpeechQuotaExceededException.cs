namespace Mitschnitt.Core.Speech;

/// <summary>Das Monatslimit des Sprachdienstes reicht für den Abschnitt nicht; der Aufrufer weicht auf die Ersatzstimme aus.</summary>
public sealed class SpeechQuotaExceededException(string message) : Exception(message);
