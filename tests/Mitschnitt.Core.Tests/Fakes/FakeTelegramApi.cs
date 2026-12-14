using Mitschnitt.Core.Telegram;

namespace Mitschnitt.Core.Tests.Fakes;

/// <summary>Telegram im Arbeitsspeicher: merkt sich Nachrichten, Audios und bestätigte Offsets.</summary>
public sealed class FakeTelegramApi : ITelegramApi
{
    public TelegramBot Bot { get; set; } = new("mitschnitt_bot", "Mitschnitt", 7);

    /// <summary>Beschreibung und Kurzbeschreibung, wie Telegram sie gerade hat.</summary>
    public string Description { get; set; } = TelegramProfile.Description;

    public string ShortDescription { get; set; } = TelegramProfile.ShortDescription;

    public int ProfilePhotos { get; set; } = 1;

    /// <summary>Aufrufe, die das Profil ändern: „setMyName:…“, „setMyDescription“, „setMyShortDescription“, „setMyProfilePhoto“.</summary>
    public List<string> ProfileCalls { get; } = [];

    /// <summary>Wird bei Profiländerungen geworfen, falls gesetzt.</summary>
    public TelegramException? ProfileFailure { get; set; }

    public List<TelegramUpdate> Updates { get; } = [];

    public List<long?> Offsets { get; } = [];

    public List<(long ChatId, string Html)> Messages { get; } = [];

    public List<(long ChatId, TelegramAudio Audio)> Audios { get; } = [];

    /// <summary>Wird bei jedem Senden geworfen, falls gesetzt.</summary>
    public TelegramException? Failure { get; set; }

    public Task<TelegramBot> GetMeAsync(CancellationToken cancellationToken) => Task.FromResult(Bot);

    public Task<IReadOnlyList<TelegramUpdate>> GetUpdatesAsync(long? offset, CancellationToken cancellationToken)
    {
        Offsets.Add(offset);
        return Task.FromResult<IReadOnlyList<TelegramUpdate>>(Updates.Where(u => offset is null || u.UpdateId >= offset).ToList());
    }

    public Task SendMessageAsync(long chatId, string html, CancellationToken cancellationToken)
    {
        if (Failure is not null)
        {
            throw Failure;
        }

        Messages.Add((chatId, html));
        return Task.CompletedTask;
    }

    public Task SendAudioAsync(long chatId, TelegramAudio audio, CancellationToken cancellationToken)
    {
        if (Failure is not null)
        {
            throw Failure;
        }

        Audios.Add((chatId, audio));
        return Task.CompletedTask;
    }

    public Task SetMyNameAsync(string name, CancellationToken cancellationToken)
    {
        Change($"setMyName:{name}");
        Bot = Bot with { Name = name };
        return Task.CompletedTask;
    }

    public Task<string> GetMyDescriptionAsync(bool isShort, CancellationToken cancellationToken) =>
        Task.FromResult(isShort ? ShortDescription : Description);

    public Task SetMyDescriptionAsync(string text, bool isShort, CancellationToken cancellationToken)
    {
        Change(isShort ? "setMyShortDescription" : "setMyDescription");
        if (isShort)
        {
            ShortDescription = text;
        }
        else
        {
            Description = text;
        }

        return Task.CompletedTask;
    }

    public Task<int> CountProfilePhotosAsync(long userId, CancellationToken cancellationToken) => Task.FromResult(ProfilePhotos);

    public Task SetMyProfilePhotoAsync(byte[] jpeg, CancellationToken cancellationToken)
    {
        Change("setMyProfilePhoto");
        ProfilePhotos++;
        return Task.CompletedTask;
    }

    private void Change(string call)
    {
        if (ProfileFailure is not null)
        {
            throw ProfileFailure;
        }

        ProfileCalls.Add(call);
    }
}
