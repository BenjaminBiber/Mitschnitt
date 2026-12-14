namespace Mitschnitt.Core.Telegram;

/// <summary>Eine MP3 für <c>sendAudio</c>.</summary>
/// <param name="FilePath">Datei auf dem Rechner.</param>
/// <param name="FileName">Dateiname im Chat.</param>
/// <param name="Title">Titel im Player.</param>
/// <param name="Performer">Interpret im Player.</param>
/// <param name="DurationSeconds">Dauer, falls bekannt.</param>
/// <param name="CaptionHtml">Beschriftung mit HTML-Auszeichnung (höchstens 1024 Zeichen) oder null.</param>
public sealed record TelegramAudio(string FilePath, string FileName, string Title, string Performer, int? DurationSeconds, string? CaptionHtml);
