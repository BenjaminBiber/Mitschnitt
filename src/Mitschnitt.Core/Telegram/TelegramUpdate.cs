namespace Mitschnitt.Core.Telegram;

/// <summary>Ein Update aus <c>getUpdates</c>.</summary>
/// <param name="UpdateId">Laufende Nummer; <c>offset = UpdateId + 1</c> bestätigt es.</param>
/// <param name="Chat">Chat der Nachricht oder null, wenn das Update keine Nachricht ist.</param>
public sealed record TelegramUpdate(long UpdateId, TelegramChat? Chat);
