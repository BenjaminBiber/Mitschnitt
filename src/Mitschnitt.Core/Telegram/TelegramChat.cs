namespace Mitschnitt.Core.Telegram;

/// <summary>Ein Chat, aus dem eine Nachricht an den Bot kam.</summary>
/// <param name="Id">Chat-ID.</param>
/// <param name="Type"><c>private</c>, <c>group</c>, <c>supergroup</c> oder <c>channel</c>.</param>
/// <param name="Name">Anzeigename (Vor- und Nachname, sonst Benutzername oder Titel).</param>
public sealed record TelegramChat(long Id, string Type, string Name)
{
    /// <summary>Privater Chat mit einer Person.</summary>
    public bool IsPrivate => Type == "private";
}
