using Mitschnitt.Core.Bridge;
using Mitschnitt.Core.Episodes;
using Mitschnitt.Core.Hosting;
using Mitschnitt.Core.Settings;
using Mitschnitt.Core.Storage.Repositories;
using Mitschnitt.Core.Telegram;
using Mitschnitt.Core.Tests.Fakes;
using Mitschnitt.Core.Tests.Sources;
using Mitschnitt.Core.Tests.Storage;

namespace Mitschnitt.Core.Tests.Telegram;

public sealed class TelegramServiceTests : TempDatabase
{
    private readonly AppPaths _paths;
    private readonly SettingsStore _settings;
    private readonly MemorySecretStore _secrets = new();
    private readonly FakeTelegramApi _api = new();
    private readonly TelegramService _service;

    public TelegramServiceTests()
    {
        _paths = new AppPaths(Path.Combine(Path.GetDirectoryName(Database.Path)!, "app"));
        _paths.EnsureCreated();
        _settings = new SettingsStore(_paths.Settings);
        var episodes = new EpisodeRepository(Database);
        var archive = new EpisodeArchive(episodes, new EpisodeTopicRepository(Database), new RatingRepository(Database), new RunRepository(Database), _paths);
        _service = new TelegramService(_settings, _secrets, _api, archive, episodes, _paths.Media);
    }

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Verbinden_nimmt_den_juengsten_privaten_Chat_und_bestaetigt_die_Updates()
    {
        _secrets.Set(SecretsEditor.TelegramService, "1:x");
        _api.Updates.Add(new TelegramUpdate(5, new TelegramChat(1, "private", "Alt")));
        _api.Updates.Add(new TelegramUpdate(7, new TelegramChat(42, "private", "Ben")));
        _api.Updates.Add(new TelegramUpdate(9, new TelegramChat(-5, "group", "Gruppe")));

        var status = await _service.ConnectAsync(Ct);

        Assert.True(status.Connected);
        Assert.True(status.Enabled);
        Assert.Equal("Ben", status.ChatName);
        Assert.Equal("mitschnitt_bot", status.BotName);
        Assert.Equal([null, 10L], _api.Offsets);
        Assert.Equal(42, _settings.Load().Telegram.ChatId);
        Assert.Equal((42L, TelegramService.ConnectedMessage), Assert.Single(_api.Messages));
    }

    [Fact]
    public async Task Verbinden_ohne_Token_oder_ohne_Nachricht()
    {
        var noToken = await Assert.ThrowsAsync<BridgeException>(() => _service.ConnectAsync(Ct));
        Assert.Equal(BridgeErrorCodes.Unavailable, noToken.Code);

        _secrets.Set(SecretsEditor.TelegramService, "1:x");
        var noMessage = await Assert.ThrowsAsync<BridgeException>(() => _service.ConnectAsync(Ct));
        Assert.Equal(BridgeErrorCodes.NotFound, noMessage.Code);
        Assert.Contains("@mitschnitt_bot", noMessage.Message);
        Assert.Null(_settings.Load().Telegram.ChatId);
    }

    [Fact]
    public async Task Profil_setzt_nur_was_abweicht_und_laesst_ein_eigenes_Bild()
    {
        _secrets.Set(SecretsEditor.TelegramService, "1:x");
        _api.Bot = new TelegramBot("mein_mitschnitt_bot", "Mein Bot", 7);
        _api.Description = "";
        _api.ShortDescription = "";
        _api.ProfilePhotos = 0;

        var first = await _service.SetUpProfileAsync(Ct);
        var second = await _service.SetUpProfileAsync(Ct);

        Assert.Equal("mein_mitschnitt_bot", first.BotName);
        Assert.Equal(["Name", "Beschreibung", "Bild"], first.Changed);
        Assert.Empty(first.Notes);
        Assert.Equal(
            [$"setMyName:{TelegramProfile.Name}", "setMyDescription", "setMyShortDescription", "setMyProfilePhoto"],
            _api.ProfileCalls);
        Assert.Empty(second.Changed);
        Assert.Equal(4, _api.ProfileCalls.Count);
    }

    [Fact]
    public async Task Profilfehler_werden_Hinweise_und_Verbinden_klappt_trotzdem()
    {
        _secrets.Set(SecretsEditor.TelegramService, "1:x");
        _api.Bot = new TelegramBot("mein_mitschnitt_bot", "Mein Bot", 7);
        _api.ProfilePhotos = 0;
        _api.ProfileFailure = new TelegramException("Telegram bremst gerade – zu viele Nachrichten in kurzer Zeit.");
        _api.Updates.Add(new TelegramUpdate(3, new TelegramChat(42, "private", "Ben")));

        var status = await _service.ConnectAsync(Ct);

        Assert.True(status.Connected);
        Assert.NotNull(status.Profile);
        Assert.Empty(status.Profile.Changed);
        Assert.Equal(
            ["Name nicht gesetzt: Telegram bremst gerade – zu viele Nachrichten in kurzer Zeit.",
             "Bild nicht gesetzt: Telegram bremst gerade – zu viele Nachrichten in kurzer Zeit."],
            status.Profile.Notes);
        Assert.Equal((42L, TelegramService.ConnectedMessage), Assert.Single(_api.Messages));
    }

    [Fact]
    public async Task Profil_braucht_den_Token()
    {
        var error = await Assert.ThrowsAsync<BridgeException>(() => _service.SetUpProfileAsync(Ct));
        Assert.Equal(BridgeErrorCodes.Unavailable, error.Code);
    }

    [Fact]
    public void Profilbild_ist_ein_JPG_und_die_Texte_passen_in_Telegrams_Grenzen()
    {
        var photo = TelegramProfile.Photo();

        Assert.Equal([0xff, 0xd8], photo[..2]);
        Assert.Equal([0xff, 0xd9], photo[^2..]);
        Assert.InRange(photo.Length, 1_000, 5_000_000);
        Assert.InRange(TelegramProfile.Name.Length, 1, 64);
        Assert.InRange(TelegramProfile.ShortDescription.Length, 1, 120);
        Assert.InRange(TelegramProfile.Description.Length, 1, 512);
    }

    [Fact]
    public async Task Trennen_vergisst_den_Chat_und_Test_braucht_ihn()
    {
        Connect();

        var status = _service.Disconnect();

        Assert.False(status.Connected);
        Assert.False(status.Enabled);
        Assert.True(status.TokenSet);
        var error = await Assert.ThrowsAsync<BridgeException>(() => _service.SendTestAsync(Ct));
        Assert.Equal(BridgeErrorCodes.Unavailable, error.Code);
    }

    [Fact]
    public async Task Zustellung_schickt_Audio_und_Bericht()
    {
        Connect();
        var id = AddEpisode(withAudio: true);

        var note = await _service.DeliverAsync(id, Ct);

        Assert.Null(note);
        var (chatId, audio) = Assert.Single(_api.Audios);
        Assert.Equal(42, chatId);
        Assert.Equal("Folge", audio.Title);
        Assert.Equal("Mitschnitt", audio.Performer);
        Assert.Equal(372, audio.DurationSeconds);
        Assert.Equal("Mitschnitt 2026-03-01 – Folge.mp3", audio.FileName);
        var report = Assert.Single(_api.Messages);
        Assert.Contains("<b>1 · Thema</b>", report.Html);
    }

    [Fact]
    public async Task Nur_Audio_gewaehlt_ohne_Audio_schickt_den_Bericht()
    {
        Connect(sendReport: false);
        var id = AddEpisode(withAudio: false);

        Assert.Null(await _service.DeliverAsync(id, Ct));

        Assert.Empty(_api.Audios);
        Assert.Single(_api.Messages);
    }

    [Fact]
    public async Task Nur_Audio_gewaehlt_schickt_keinen_Bericht()
    {
        Connect(sendReport: false);
        var id = AddEpisode(withAudio: true);

        await _service.DeliverAsync(id, Ct);

        Assert.Single(_api.Audios);
        Assert.Empty(_api.Messages);
    }

    [Fact]
    public async Task Flaute_schickt_nur_einen_Hinweis()
    {
        Connect();
        var id = AddEpisode(withAudio: false, kind: EpisodeKind.Nothing);

        await _service.DeliverAsync(id, Ct);

        Assert.Empty(_api.Audios);
        Assert.EndsWith("Diesmal nichts Berichtenswertes", Assert.Single(_api.Messages).Html);
    }

    [Fact]
    public async Task Ausgeschaltet_sendet_nichts_und_Fehler_werden_zum_Hinweis()
    {
        Connect(enabled: false);
        var id = AddEpisode(withAudio: true);
        Assert.Null(await _service.DeliverAsync(id, Ct));
        Assert.Empty(_api.Messages);

        Connect();
        _api.Failure = new TelegramException("Telegram ist nicht erreichbar.");
        Assert.Equal("Telegram: Folge nicht gesendet – Telegram ist nicht erreichbar.", await _service.DeliverAsync(id, Ct));

        _secrets.Clear(SecretsEditor.TelegramService);
        Assert.Equal("Telegram: Kein Bot-Token hinterlegt – Folge nicht gesendet.", await _service.DeliverAsync(id, Ct));
    }

    [Fact]
    public async Task Erneut_senden_auch_wenn_die_Zustellung_aus_ist()
    {
        Connect(enabled: false);
        var id = AddEpisode(withAudio: true);

        var result = await _service.SendEpisodeAsync(id, Ct);

        Assert.True(result.Audio);
        Assert.True(result.Report);
        var missing = await Assert.ThrowsAsync<BridgeException>(() => _service.SendEpisodeAsync(id + 100, Ct));
        Assert.Equal(BridgeErrorCodes.NotFound, missing.Code);
        _api.Failure = new TelegramException("Telegram lehnt den Bot-Token ab.");
        var failed = await Assert.ThrowsAsync<BridgeException>(() => _service.SendEpisodeAsync(id, Ct));
        Assert.Equal(BridgeErrorCodes.Unavailable, failed.Code);
        Assert.Equal("Telegram lehnt den Bot-Token ab.", failed.Message);
    }

    private void Connect(bool enabled = true, bool sendReport = true)
    {
        _secrets.Set(SecretsEditor.TelegramService, "1:x");
        _settings.Save(_settings.Load() with
        {
            Telegram = new TelegramSettings { Enabled = enabled, ChatId = 42, ChatName = "Ben", SendAudio = true, SendReport = sendReport },
        });
    }

    private long AddEpisode(bool withAudio, EpisodeKind kind = EpisodeKind.Full)
    {
        var runId = new RunRepository(Database).Add(new Run
        {
            Trigger = RunTrigger.Manual, Status = RunStatus.Succeeded, CollectSince = T0, StartedAt = T0, FinishedAt = T0,
        });
        var episodes = new EpisodeRepository(Database);
        var id = episodes.Add(new Episode { RunId = runId, Kind = kind, Title = "Folge", Hook = "Hook", Script = "{}", CreatedAt = T0 });
        if (kind != EpisodeKind.Nothing)
        {
            new EpisodeTopicRepository(Database).Add(new EpisodeTopic { EpisodeId = id, Position = 1, Title = "Thema", Summary = "Text", Facts = "[]" });
        }

        if (withAudio)
        {
            Directory.CreateDirectory(Path.Combine(_paths.Media, "episodes"));
            File.WriteAllBytes(Path.Combine(_paths.Media, "episodes", $"{id}.mp3"), [1, 2, 3]);
            episodes.SetAudio(id, $"episodes/{id}.mp3", AudioVoice.Elevenlabs, 372);
        }

        return id;
    }
}
