namespace Mitschnitt.Core.Telegram;

/// <summary>Die Aufrufe der Telegram Bot API, die Mitschnitt braucht (research.md › R15).</summary>
public interface ITelegramApi
{
    /// <summary>Prüft den Token und liefert den Bot.</summary>
    /// <exception cref="TelegramException">Kein Token, abgelehnt oder nicht erreichbar.</exception>
    Task<TelegramBot> GetMeAsync(CancellationToken cancellationToken);

    /// <summary>Liest wartende Nachrichten an den Bot; <paramref name="offset"/> bestätigt alle älteren.</summary>
    /// <exception cref="TelegramException">Kein Token, abgelehnt (z. B. Webhook eingerichtet) oder nicht erreichbar.</exception>
    Task<IReadOnlyList<TelegramUpdate>> GetUpdatesAsync(long? offset, CancellationToken cancellationToken);

    /// <summary>Schickt eine Textnachricht mit HTML-Auszeichnung, ohne Linkvorschau.</summary>
    /// <exception cref="TelegramException">Kein Token, abgelehnt oder nicht erreichbar.</exception>
    Task SendMessageAsync(long chatId, string html, CancellationToken cancellationToken);

    /// <summary>Schickt eine MP3 als Audio.</summary>
    /// <exception cref="TelegramException">Kein Token, abgelehnt oder nicht erreichbar.</exception>
    Task SendAudioAsync(long chatId, TelegramAudio audio, CancellationToken cancellationToken);

    /// <summary>Setzt den Anzeigenamen des Bots (<c>setMyName</c>).</summary>
    /// <exception cref="TelegramException">Kein Token, abgelehnt oder nicht erreichbar.</exception>
    Task SetMyNameAsync(string name, CancellationToken cancellationToken);

    /// <summary>Liest die Beschreibung (<c>getMyDescription</c>) oder mit <paramref name="isShort"/> die Kurzbeschreibung.</summary>
    /// <exception cref="TelegramException">Kein Token, abgelehnt oder nicht erreichbar.</exception>
    Task<string> GetMyDescriptionAsync(bool isShort, CancellationToken cancellationToken);

    /// <summary>Setzt die Beschreibung (<c>setMyDescription</c>) oder mit <paramref name="isShort"/> die Kurzbeschreibung.</summary>
    /// <exception cref="TelegramException">Kein Token, abgelehnt oder nicht erreichbar.</exception>
    Task SetMyDescriptionAsync(string text, bool isShort, CancellationToken cancellationToken);

    /// <summary>Zählt die Profilbilder eines Nutzers oder Bots (<c>getUserProfilePhotos</c>).</summary>
    /// <exception cref="TelegramException">Kein Token, abgelehnt oder nicht erreichbar.</exception>
    Task<int> CountProfilePhotosAsync(long userId, CancellationToken cancellationToken);

    /// <summary>Setzt das Profilbild des Bots aus einem JPG (<c>setMyProfilePhoto</c>, Bot API 9.4).</summary>
    /// <exception cref="TelegramException">Kein Token, abgelehnt oder nicht erreichbar.</exception>
    Task SetMyProfilePhotoAsync(byte[] jpeg, CancellationToken cancellationToken);
}
