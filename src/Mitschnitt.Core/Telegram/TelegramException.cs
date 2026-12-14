namespace Mitschnitt.Core.Telegram;

/// <summary>Telegram ist nicht eingerichtet, lehnt ab oder antwortet nicht. Die Meldung ist deutsch und enthält nie den Token.</summary>
public sealed class TelegramException(string message) : Exception(message);
