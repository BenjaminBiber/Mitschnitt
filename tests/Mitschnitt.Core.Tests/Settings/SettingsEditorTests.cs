using System.Text.Json;
using System.Text.Json.Nodes;
using Mitschnitt.Core.Bridge;
using Mitschnitt.Core.Settings;

namespace Mitschnitt.Core.Tests.Settings;

public sealed class SettingsEditorTests : IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), "mitschnitt-settings-editor-" + Guid.NewGuid().ToString("N"));
    private readonly SettingsStore _store;
    private readonly SettingsEditor _editor;

    public SettingsEditorTests()
    {
        _store = new SettingsStore(Path.Combine(_directory, "settings.json"));
        _editor = new SettingsEditor(_store, new SettingsValidator(path => path == @"C:\Ausgabe"));
    }

    public void Dispose()
    {
        if (Directory.Exists(_directory))
        {
            Directory.Delete(_directory, true);
        }
    }

    [Fact]
    public void Get_liefert_Format_von_settings_json_mit_Enums_als_Text()
    {
        var json = _editor.Get();

        Assert.Equal(1, json["schemaVersion"]!.GetValue<int>());
        Assert.Equal("Tuesday", json["schedule"]!["days"]![0]!.GetValue<string>());
        Assert.Equal("elevenlabs", json["speech"]!["provider"]!.GetValue<string>());
        Assert.Equal("lively", json["speech"]!["style"]!.GetValue<string>());
        Assert.Equal("opus", json["models"]!["script"]!.GetValue<string>());
    }

    [Fact]
    public void Save_behaelt_den_verbundenen_Telegram_Chat_und_prueft_die_Auswahl()
    {
        _store.Save(_store.Load() with { Telegram = new TelegramSettings { ChatId = 42, ChatName = "Ben" } });
        var json = _editor.Get();
        json["telegram"]!["chatId"] = 7;
        json["telegram"]!["chatName"] = "Fremd";
        json["telegram"]!["enabled"] = true;
        json["telegram"]!["sendReport"] = false;

        var saved = _editor.Save(JsonSerializer.SerializeToElement(json));

        Assert.Equal(42, saved["telegram"]!["chatId"]!.GetValue<long>());
        Assert.Equal("Ben", saved["telegram"]!["chatName"]!.GetValue<string>());
        Assert.True(_store.Load().Telegram is { Enabled: true, SendAudio: true, SendReport: false, ChatId: 42 });

        json["telegram"]!["sendAudio"] = false;
        var error = Assert.Throws<BridgeException>(() => _editor.Save(JsonSerializer.SerializeToElement(json)));
        Assert.Equal("Für Telegram muss Audio oder Bericht gewählt sein.", error.Message);
    }

    [Fact]
    public void Save_speichert_gueltige_Einstellungen()
    {
        var json = _editor.Get();
        json["maxTopics"] = 4;
        json["schedule"]!["days"] = new System.Text.Json.Nodes.JsonArray("Monday", "Thursday");
        json["schedule"]!["time"] = " 07:30 ";
        json["speech"]!["provider"] = "windows";
        json["outputFolder"] = @"C:\Ausgabe";
        json["claude"]!["executablePath"] = "  ";

        var saved = _editor.Save(Parse(json.ToJsonString()));

        var settings = _store.Load();
        Assert.Equal(4, settings.MaxTopics);
        Assert.Equal([DayOfWeek.Monday, DayOfWeek.Thursday], settings.Schedule.Days);
        Assert.Equal("07:30", settings.Schedule.Time);
        Assert.Equal(SpeechProvider.Windows, settings.Speech.Provider);
        Assert.Equal(@"C:\Ausgabe", settings.OutputFolder);
        Assert.Null(settings.Claude.ExecutablePath);
        Assert.Equal("windows", saved["speech"]!["provider"]!.GetValue<string>());
    }

    [Fact]
    public void Save_lehnt_Ungueltiges_mit_allen_Meldungen_ab_und_speichert_nichts()
    {
        var json = _editor.Get();
        json["maxTopics"] = 1;
        json["showcaseSlots"] = 2;
        json["schedule"]!["days"] = new System.Text.Json.Nodes.JsonArray();

        var error = Assert.Throws<BridgeException>(() => _editor.Save(Parse(json.ToJsonString())));

        Assert.Equal(BridgeErrorCodes.Validation, error.Code);
        Assert.Contains("Wochentag", error.Message);
        Assert.Contains("Projekt-Plätze", error.Message);
        Assert.Equal(2, error.Message.Split('\n').Length);
        Assert.False(File.Exists(Path.Combine(_directory, "settings.json")));
    }

    [Theory]
    [InlineData("{\"maxTopics\":\"viele\"}")]
    [InlineData("{\"schedule\":null}")]
    [InlineData("{\"speech\":{\"provider\":\"lautsprecher\"}}")]
    [InlineData("{\"schedule\":{\"days\":[\"Funday\"]}}")]
    [InlineData("[]")]
    public void Save_lehnt_falsche_Typen_als_VALIDATION_ab(string json)
    {
        var error = Assert.Throws<BridgeException>(() => _editor.Save(Parse(json)));

        Assert.Equal(BridgeErrorCodes.Validation, error.Code);
    }

    [Fact]
    public void Save_behaelt_den_Stand_der_Ersteinrichtung()
    {
        _store.Save(new AppSettings { OnboardingCompleted = true });
        var json = _editor.Get();
        json["onboardingCompleted"] = false;

        _editor.Save(Parse(json.ToJsonString()));

        Assert.True(_store.Load().OnboardingCompleted);
    }

    [Fact]
    public void Fehlende_Felder_bekommen_Defaults()
    {
        _editor.Save(Parse("{\"enabled\":false}"));

        var settings = _store.Load();
        Assert.False(settings.Enabled);
        Assert.Equal(6, settings.MaxTopics);
    }

    [Fact]
    public void SetAreaPriority_speichert_und_Save_laesst_die_Wichtigkeit_stehen()
    {
        _editor.SetAreaPriority("agrar", AreaPriority.High);
        _editor.SetAreaPriority("ki", AreaPriority.Low);
        Assert.Equal("high", _editor.Get()["areaPriorities"]!["agrar"]!.GetValue<string>());

        var json = _editor.Get();
        json["areaPriorities"] = new JsonObject { ["tech"] = "low" };
        _editor.Save(Parse(json.ToJsonString()));

        var stored = _store.Load().AreaPriorities;
        Assert.Equal(AreaPriority.High, stored["agrar"]);
        Assert.Equal(AreaPriority.Low, stored["ki"]);
        Assert.False(stored.ContainsKey("tech"));

        _editor.SetAreaPriority("agrar", AreaPriority.Normal);
        Assert.False(_store.Load().AreaPriorities.ContainsKey("agrar"));
    }

    [Fact]
    public void SetAreaPriority_lehnt_unbekannten_Bereich_ab()
    {
        var error = Assert.Throws<BridgeException>(() => _editor.SetAreaPriority("mode", AreaPriority.High));
        Assert.Equal(BridgeErrorCodes.Validation, error.Code);
    }

    private static JsonElement Parse(string json) => JsonDocument.Parse(json).RootElement.Clone();
}
