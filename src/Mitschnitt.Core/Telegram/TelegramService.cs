using Mitschnitt.Core.Abstractions;
using Mitschnitt.Core.Bridge;
using Mitschnitt.Core.Delivery;
using Mitschnitt.Core.Episodes;
using Mitschnitt.Core.Pipeline.Steps;
using Mitschnitt.Core.Settings;
using Mitschnitt.Core.Storage.Repositories;

namespace Mitschnitt.Core.Telegram;

/// <summary>
/// Zustellung über den eigenen Telegram-Bot (spec.md › FR-053 bis FR-055, research.md › R15): Chat verbinden und trennen,
/// Testnachricht, Folge auf Wunsch senden und nach jedem Lauf automatisch zustellen. Geschrieben wird nur in den
/// verbundenen Chat; eingehende Nachrichten liest nur <see cref="ConnectAsync"/>.
/// </summary>
public sealed class TelegramService : IEpisodeDelivery
{
    /// <summary>Größte Audio, die Telegram von Bots annimmt.</summary>
    public const long MaxAudioBytes = 50L * 1024 * 1024;

    /// <summary>Text der Testnachricht.</summary>
    public const string TestMessage = "<b>Mitschnitt</b>\nTestnachricht: Die Verbindung steht. Hier kommen deine Folgen an.";

    /// <summary>Text nach dem Verbinden.</summary>
    public const string ConnectedMessage = "<b>Mitschnitt</b>\nVerbunden. Ab jetzt kommen deine Folgen hier an.";

    private readonly SettingsStore _settings;
    private readonly ISecretStore _secrets;
    private readonly ITelegramApi _api;
    private readonly EpisodeArchive _archive;
    private readonly EpisodeRepository _episodes;
    private readonly string _mediaFolder;
    private readonly TimeProvider _time;
    private readonly Lock _lock = new();

    /// <summary>Erzeugt den Dienst; das Datum im Bericht steht in der Zeitzone von <paramref name="time"/>.</summary>
    public TelegramService(
        SettingsStore settings,
        ISecretStore secrets,
        ITelegramApi api,
        EpisodeArchive archive,
        EpisodeRepository episodes,
        string mediaFolder,
        TimeProvider? time = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(mediaFolder);
        _settings = settings ?? throw new ArgumentNullException(nameof(settings));
        _secrets = secrets ?? throw new ArgumentNullException(nameof(secrets));
        _api = api ?? throw new ArgumentNullException(nameof(api));
        _archive = archive ?? throw new ArgumentNullException(nameof(archive));
        _episodes = episodes ?? throw new ArgumentNullException(nameof(episodes));
        _mediaFolder = mediaFolder;
        _time = time ?? TimeProvider.System;
    }

    /// <summary>Bridge-Anfrage <c>telegram.status</c>.</summary>
    public TelegramStatus Status(string? botName = null)
    {
        var telegram = _settings.Load().Telegram;
        return new TelegramStatus
        {
            TokenSet = _secrets.Has(SecretsEditor.TelegramService),
            Connected = telegram.ChatId is not null,
            ChatId = telegram.ChatId,
            ChatName = telegram.ChatId is null ? null : telegram.ChatName,
            BotName = botName,
            Enabled = telegram.Enabled,
            SendAudio = telegram.SendAudio,
            SendReport = telegram.SendReport,
        };
    }

    /// <summary>
    /// Bridge-Anfrage <c>telegram.profile</c>: setzt Name, Beschreibungen und Profilbild des Bots (<see cref="TelegramProfile"/>).
    /// Geändert wird nur, was abweicht; ein vorhandenes Profilbild bleibt. Fehler einzelner Teile landen in den Hinweisen.
    /// </summary>
    /// <exception cref="BridgeException"><c>UNAVAILABLE</c> ohne Token oder wenn Telegram den Token ablehnt.</exception>
    public async Task<TelegramProfileResult> SetUpProfileAsync(CancellationToken cancellationToken)
    {
        RequireToken();
        TelegramBot bot;
        try
        {
            bot = await _api.GetMeAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (TelegramException ex)
        {
            throw new BridgeException(BridgeErrorCodes.Unavailable, ex.Message);
        }

        return await ApplyProfileAsync(bot, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Bridge-Anfrage <c>telegram.connect</c>: richtet das Profil des Bots ein, übernimmt den privaten Chat der jüngsten Nachricht
    /// an den Bot, bestätigt die gelesenen Updates, schaltet die automatische Zustellung ein und schickt eine Bestätigung.
    /// </summary>
    /// <exception cref="BridgeException"><c>UNAVAILABLE</c> ohne Token oder bei Fehlern von Telegram; <c>NOT_FOUND</c>, solange
    /// niemand dem Bot privat geschrieben hat.</exception>
    public async Task<TelegramStatus> ConnectAsync(CancellationToken cancellationToken)
    {
        RequireToken();
        try
        {
            var bot = await _api.GetMeAsync(cancellationToken).ConfigureAwait(false);
            var profile = await ApplyProfileAsync(bot, cancellationToken).ConfigureAwait(false);
            var updates = await _api.GetUpdatesAsync(null, cancellationToken).ConfigureAwait(false);
            var chat = updates.Where(u => u.Chat is { IsPrivate: true }).MaxBy(u => u.UpdateId)?.Chat;
            if (updates.Count > 0)
            {
                // Bestätigen, damit ein späteres Verbinden nur neue Nachrichten sieht.
                await _api.GetUpdatesAsync(updates.Max(u => u.UpdateId) + 1, cancellationToken).ConfigureAwait(false);
            }

            if (chat is null)
            {
                var name = bot.Username.Length > 0 ? $"@{bot.Username}" : "deinem Bot";
                throw new BridgeException(BridgeErrorCodes.NotFound,
                    $"Noch keine Nachricht an {name}. Schreib dem Bot in Telegram „/start“ und verbinde dann erneut.");
            }

            lock (_lock)
            {
                var settings = _settings.Load();
                _settings.Save(settings with
                {
                    Telegram = settings.Telegram with { ChatId = chat.Id, ChatName = chat.Name, Enabled = true },
                });
            }

            await _api.SendMessageAsync(chat.Id, ConnectedMessage, cancellationToken).ConfigureAwait(false);
            return Status(bot.Username.Length > 0 ? bot.Username : null) with { Profile = profile };
        }
        catch (TelegramException ex)
        {
            throw new BridgeException(BridgeErrorCodes.Unavailable, ex.Message);
        }
    }

    /// <summary>Bridge-Anfrage <c>telegram.disconnect</c>: vergisst den Chat und schaltet die Zustellung aus; der Token bleibt.</summary>
    public TelegramStatus Disconnect()
    {
        lock (_lock)
        {
            var settings = _settings.Load();
            _settings.Save(settings with { Telegram = settings.Telegram with { ChatId = null, ChatName = null, Enabled = false } });
        }

        return Status();
    }

    /// <summary>Bridge-Anfrage <c>telegram.test</c>.</summary>
    /// <exception cref="BridgeException"><c>UNAVAILABLE</c> ohne Token, ohne Chat oder bei Fehlern von Telegram.</exception>
    public async Task<TelegramStatus> SendTestAsync(CancellationToken cancellationToken)
    {
        var chatId = RequireChat();
        try
        {
            await _api.SendMessageAsync(chatId, TestMessage, cancellationToken).ConfigureAwait(false);
            return Status();
        }
        catch (TelegramException ex)
        {
            throw new BridgeException(BridgeErrorCodes.Unavailable, ex.Message);
        }
    }

    /// <summary>
    /// Bridge-Anfrage <c>telegram.sendEpisode</c>: schickt die Folge nach den Schaltern Audio und Bericht, auch wenn die
    /// automatische Zustellung aus ist.
    /// </summary>
    /// <exception cref="BridgeException"><c>NOT_FOUND</c> für eine unbekannte Folge; <c>UNAVAILABLE</c> ohne Token, ohne Chat
    /// oder bei Fehlern von Telegram.</exception>
    public async Task<TelegramSendResult> SendEpisodeAsync(long episodeId, CancellationToken cancellationToken)
    {
        var chatId = RequireChat();
        var detail = _archive.Get(episodeId) ?? throw new BridgeException(BridgeErrorCodes.NotFound, "Diese Folge gibt es nicht mehr.");
        try
        {
            return await SendAsync(chatId, _settings.Load().Telegram, detail, cancellationToken).ConfigureAwait(false);
        }
        catch (TelegramException ex)
        {
            throw new BridgeException(BridgeErrorCodes.Unavailable, ex.Message);
        }
    }

    /// <inheritdoc />
    public async Task<string?> DeliverAsync(long episodeId, CancellationToken cancellationToken)
    {
        var telegram = _settings.Load().Telegram;
        if (!telegram.Enabled || telegram.ChatId is not { } chatId)
        {
            return null;
        }

        if (!_secrets.Has(SecretsEditor.TelegramService))
        {
            return "Telegram: Kein Bot-Token hinterlegt – Folge nicht gesendet.";
        }

        var detail = _archive.Get(episodeId);
        if (detail is null)
        {
            return null;
        }

        try
        {
            var result = await SendAsync(chatId, telegram, detail, cancellationToken).ConfigureAwait(false);
            return result.Notes.Count == 0 ? null : $"Telegram: {string.Join(" ", result.Notes)}";
        }
        catch (TelegramException ex)
        {
            return $"Telegram: Folge nicht gesendet – {ex.Message}";
        }
    }

    private async Task<TelegramSendResult> SendAsync(long chatId, TelegramSettings telegram, EpisodeDetail detail, CancellationToken cancellationToken)
    {
        var zone = _time.LocalTimeZone;
        var episode = detail.Episode;
        if (episode.IsNothing)
        {
            await _api.SendMessageAsync(chatId, TelegramReport.Nothing(episode, zone, FinalizeStep.NothingMessage), cancellationToken)
                .ConfigureAwait(false);
            return new TelegramSendResult(false, true, []);
        }

        var notes = new List<string>();
        var audioSent = false;
        var audioPath = MediaUrl.FullPath(_mediaFolder, _episodes.Get(episode.Id)?.AudioFile);
        var hasAudio = audioPath is not null && File.Exists(audioPath);
        if (telegram.SendAudio && hasAudio)
        {
            if (new FileInfo(audioPath!).Length > MaxAudioBytes)
            {
                notes.Add("Die Audio ist größer als 50 MB und wurde nicht gesendet.");
            }
            else
            {
                var date = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(episode.CreatedAt, zone).DateTime);
                var audio = new TelegramAudio(audioPath!, EpisodeExporter.FileName(date, episode.Title), episode.Title,
                    TelegramReport.Performer, episode.DurationSeconds, TelegramReport.AudioCaption(episode));
                await _api.SendAudioAsync(chatId, audio, cancellationToken).ConfigureAwait(false);
                audioSent = true;
            }
        }

        // Ohne gesendete Audio (nur Text, zu groß oder nicht gewählt) kommt immer der Bericht.
        var sendReport = telegram.SendReport || !audioSent;
        if (sendReport)
        {
            foreach (var message in TelegramReport.Build(detail, zone))
            {
                await _api.SendMessageAsync(chatId, message, cancellationToken).ConfigureAwait(false);
            }
        }

        return new TelegramSendResult(audioSent, sendReport, notes);
    }

    private async Task<TelegramProfileResult> ApplyProfileAsync(TelegramBot bot, CancellationToken cancellationToken)
    {
        var changed = new List<string>();
        var notes = new List<string>();

        async Task Step(string part, Func<Task<bool>> run)
        {
            try
            {
                if (await run().ConfigureAwait(false))
                {
                    changed.Add(part);
                }
            }
            catch (TelegramException ex)
            {
                notes.Add($"{part} nicht gesetzt: {ex.Message}");
            }
        }

        await Step("Name", async () =>
        {
            if (bot.Name == TelegramProfile.Name)
            {
                return false;
            }

            await _api.SetMyNameAsync(TelegramProfile.Name, cancellationToken).ConfigureAwait(false);
            return true;
        }).ConfigureAwait(false);

        await Step("Beschreibung", async () =>
        {
            var any = false;
            foreach (var (isShort, text) in new[] { (false, TelegramProfile.Description), (true, TelegramProfile.ShortDescription) })
            {
                if (await _api.GetMyDescriptionAsync(isShort, cancellationToken).ConfigureAwait(false) != text)
                {
                    await _api.SetMyDescriptionAsync(text, isShort, cancellationToken).ConfigureAwait(false);
                    any = true;
                }
            }

            return any;
        }).ConfigureAwait(false);

        // Ein eigenes Bild, das jemand bei BotFather gesetzt hat, bleibt; jedes Setzen legt sonst ein weiteres Bild an.
        await Step("Bild", async () =>
        {
            if (bot.Id != 0 && await _api.CountProfilePhotosAsync(bot.Id, cancellationToken).ConfigureAwait(false) > 0)
            {
                return false;
            }

            await _api.SetMyProfilePhotoAsync(TelegramProfile.Photo(), cancellationToken).ConfigureAwait(false);
            return true;
        }).ConfigureAwait(false);

        return new TelegramProfileResult(bot.Username.Length > 0 ? bot.Username : null, changed, notes);
    }

    private void RequireToken()
    {
        if (!_secrets.Has(SecretsEditor.TelegramService))
        {
            throw new BridgeException(BridgeErrorCodes.Unavailable, "Zuerst den Bot-Token hinterlegen.");
        }
    }

    private long RequireChat()
    {
        RequireToken();
        return _settings.Load().Telegram.ChatId
            ?? throw new BridgeException(BridgeErrorCodes.Unavailable, "Noch kein Telegram-Chat verbunden.");
    }
}
