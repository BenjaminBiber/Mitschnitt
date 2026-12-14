namespace Mitschnitt.Core.Telegram;

/// <summary>Ergebnis von <see cref="TelegramService.SetUpProfileAsync"/>.</summary>
/// <param name="BotName">Benutzername des Bots ohne <c>@</c>, falls bekannt.</param>
/// <param name="Changed">Was geändert wurde: „Name“, „Bild“, „Beschreibung“.</param>
/// <param name="Notes">Was nicht ging, je ein Satz; der Bot funktioniert trotzdem.</param>
public sealed record TelegramProfileResult(string? BotName, IReadOnlyList<string> Changed, IReadOnlyList<string> Notes);
