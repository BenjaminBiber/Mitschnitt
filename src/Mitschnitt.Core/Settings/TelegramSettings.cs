namespace Mitschnitt.Core.Settings;

/// <summary>
/// Zustellung über den eigenen Telegram-Bot (research.md › R15). Der Bot-Token liegt im Schlüsselspeicher
/// (<see cref="SecretsEditor.TelegramService"/>); <see cref="ChatId"/> und <see cref="ChatName"/> setzt nur das Verbinden.
/// </summary>
public sealed record TelegramSettings
{
    /// <summary>Fertige Folgen automatisch senden.</summary>
    public bool Enabled { get; init; }

    /// <summary>Verbundener privater Chat oder null.</summary>
    public long? ChatId { get; init; }

    /// <summary>Anzeigename des verbundenen Chats.</summary>
    public string? ChatName { get; init; }

    /// <summary>Audio senden.</summary>
    public bool SendAudio { get; init; } = true;

    /// <summary>Bericht zum Lesen senden.</summary>
    public bool SendReport { get; init; } = true;
}
