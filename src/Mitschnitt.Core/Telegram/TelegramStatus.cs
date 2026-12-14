namespace Mitschnitt.Core.Telegram;

/// <summary>Zustand der Telegram-Zustellung für die Oberfläche (contracts/webview-bridge.md › Telegram); nie der Token.</summary>
public sealed record TelegramStatus
{
    /// <summary>Bot-Token hinterlegt.</summary>
    public required bool TokenSet { get; init; }

    /// <summary>Chat verbunden.</summary>
    public required bool Connected { get; init; }

    /// <summary>Verbundener Chat (wie <c>settings.telegram.chatId</c>).</summary>
    public long? ChatId { get; init; }

    /// <summary>Name des verbundenen Chats.</summary>
    public string? ChatName { get; init; }

    /// <summary>Benutzername des Bots, nur nach dem Verbinden bekannt.</summary>
    public string? BotName { get; init; }

    /// <summary>Folgen automatisch senden.</summary>
    public required bool Enabled { get; init; }

    /// <summary>Audio senden.</summary>
    public required bool SendAudio { get; init; }

    /// <summary>Bericht senden.</summary>
    public required bool SendReport { get; init; }

    /// <summary>Nur nach <c>telegram.connect</c>: was am Profil des Bots gesetzt wurde.</summary>
    public TelegramProfileResult? Profile { get; init; }
}
