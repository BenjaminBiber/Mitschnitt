namespace Mitschnitt.Core.Telegram;

/// <summary>
/// Wie sich der eigene Bot in Telegram zeigt (research.md › R15): Mitschnitt setzt Name, Beschreibungen und Profilbild selbst,
/// damit nach <c>/newbot</c> nichts mehr bei BotFather einzustellen ist.
/// </summary>
public static class TelegramProfile
{
    /// <summary>Anzeigename des Bots (Telegram erlaubt bis 64 Zeichen).</summary>
    public const string Name = "Mitschnitt";

    /// <summary>Kurzbeschreibung im Profil des Bots (bis 120 Zeichen).</summary>
    public const string ShortDescription = "Deine Mitschnitt-Folgen: als Audio, als Bericht zum Lesen oder beides.";

    /// <summary>Beschreibung im leeren Chat vor „Starten“ (bis 512 Zeichen).</summary>
    public const string Description =
        "Hier kommen deine Mitschnitt-Folgen an – als Audio, als Bericht zum Lesen oder beides.\n\n"
        + "Tippe auf „Starten“ und verbinde den Chat dann in der Mitschnitt-App unter Einstellungen › Telegram. "
        + "Der Bot schreibt nur in diesen Chat und liest keine Befehle.";

    private const string PhotoResource = "Mitschnitt.Core.Telegram.bot-photo.jpg";

    /// <summary>Profilbild als JPG (640 px, erzeugt von <c>tools/icons/build-icons.mjs</c> aus <c>telegram-avatar.svg</c>).</summary>
    public static byte[] Photo()
    {
        using var stream = typeof(TelegramProfile).Assembly.GetManifestResourceStream(PhotoResource)
            ?? throw new InvalidOperationException($"Ressource {PhotoResource} fehlt.");
        using var copy = new MemoryStream();
        stream.CopyTo(copy);
        return copy.ToArray();
    }
}
