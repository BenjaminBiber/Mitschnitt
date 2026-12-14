namespace Mitschnitt.Core.Telegram;

/// <summary>Der Bot hinter dem Token.</summary>
/// <param name="Username">Benutzername ohne <c>@</c>.</param>
/// <param name="Name">Anzeigename.</param>
/// <param name="Id">Benutzerkennung des Bots (für <c>getUserProfilePhotos</c>); 0, wenn unbekannt.</param>
public sealed record TelegramBot(string Username, string Name, long Id = 0);
