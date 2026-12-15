using Mitschnitt.Core.Settings;

namespace Mitschnitt.Core.Tests.Settings;

public sealed class SettingsStoreTests : IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), "mitschnitt-settings-" + Guid.NewGuid().ToString("N"));
    private readonly string _path;

    public SettingsStoreTests()
    {
        _path = Path.Combine(_directory, "settings.json");
    }

    public void Dispose()
    {
        if (Directory.Exists(_directory))
        {
            Directory.Delete(_directory, true);
        }
    }

    [Fact]
    public void Ohne_Datei_gelten_die_Defaults()
    {
        var settings = new SettingsStore(_path).Load();

        Assert.Equal(1, settings.SchemaVersion);
        Assert.True(settings.Enabled);
        Assert.True(settings.Autostart);
        Assert.True(settings.Cassette3d);
        Assert.False(settings.MaterialMode);
        Assert.False(settings.OnboardingCompleted);
        Assert.Equal([DayOfWeek.Tuesday, DayOfWeek.Friday], settings.Schedule.Days);
        Assert.Equal("06:00", settings.Schedule.Time);
        Assert.Equal(60, settings.Schedule.LeadMinutes);
        Assert.Equal(7, settings.FreshnessDays);
        Assert.Equal(6, settings.MaxTopics);
        Assert.Equal(2, settings.ShowcaseSlots);
        Assert.Equal(60, settings.MinScore);
        Assert.Equal(360, settings.MaxDialogueSeconds);
        Assert.Equal(60, settings.MaxClosingSeconds);
        Assert.Equal(6200, settings.MaxEpisodeChars);
        Assert.Equal("haiku", settings.Models.Prefilter);
        Assert.Equal("opus", settings.Models.Script);
        Assert.Equal("standard", settings.Claude.Profile);
        Assert.Null(settings.Claude.ExecutablePath);
        Assert.Equal(SpeechProvider.Elevenlabs, settings.Speech.Provider);
        Assert.Equal(SpeechStyle.Lively, settings.Speech.Style);
        Assert.Null(settings.OutputFolder);
        Assert.Equal(56000, settings.Limits.ElevenLabsCreditsPerMonth);
        Assert.Equal(10m, settings.Limits.XUsdPerMonth);
        Assert.Equal(80, settings.Limits.WarnAtPercent);
        Assert.Equal(50, settings.XApi.MaxPostsPerSource);
        Assert.Equal(200, settings.XApi.MaxPostsPerRun);
        Assert.Empty(new SettingsValidator(_ => true).Validate(settings));
    }

    [Fact]
    public void Speichern_und_Laden_ergibt_dieselben_Werte()
    {
        var store = new SettingsStore(_path);
        var settings = new AppSettings
        {
            MaxTopics = 8,
            Cassette3d = false,
            Schedule = new ScheduleSettings { Days = [DayOfWeek.Monday], Time = "07:30" },
            Speech = new SpeechSettings { Provider = SpeechProvider.Windows, Style = SpeechStyle.Neutral },
            OutputFolder = @"C:\Podcasts",
        };

        store.Save(settings);
        var loaded = store.Load();

        Assert.Equal(8, loaded.MaxTopics);
        Assert.False(loaded.Cassette3d);
        Assert.Equal([DayOfWeek.Monday], loaded.Schedule.Days);
        Assert.Equal("07:30", loaded.Schedule.Time);
        Assert.Equal(SpeechProvider.Windows, loaded.Speech.Provider);
        Assert.Equal(@"C:\Podcasts", loaded.OutputFolder);
    }

    [Fact]
    public void Gespeichertes_JSON_folgt_dem_Schema()
    {
        new SettingsStore(_path).Save(new AppSettings());

        var json = File.ReadAllText(_path);
        Assert.Contains("\"schemaVersion\": 1", json);
        Assert.Contains("\"cassette3d\": true", json);
        Assert.Contains("\"Tuesday\"", json);
        Assert.Contains("\"provider\": \"elevenlabs\"", json);
        Assert.Contains("\"style\": \"lively\"", json);
        Assert.Contains("\"maxPostsPerRun\": 200", json);
    }

    [Fact]
    public void Erneutes_Speichern_behaelt_die_vorige_Fassung_als_bak()
    {
        var store = new SettingsStore(_path);
        store.Save(new AppSettings { MaxTopics = 3 });
        store.Save(new AppSettings { MaxTopics = 4 });

        Assert.True(File.Exists(store.BackupPath));
        Assert.Contains("\"maxTopics\": 3", File.ReadAllText(store.BackupPath));
        Assert.Contains("\"maxTopics\": 4", File.ReadAllText(_path));
        Assert.False(File.Exists(_path + ".tmp"));
    }

    [Fact]
    public void Unlesbare_Datei_faellt_auf_bak_zurueck()
    {
        var store = new SettingsStore(_path);
        store.Save(new AppSettings { MaxTopics = 3 });
        store.Save(new AppSettings { MaxTopics = 4 });
        File.WriteAllText(_path, "{ kaputt");

        Assert.Equal(3, store.Load().MaxTopics);
    }

    [Fact]
    public void Unlesbare_Datei_ohne_bak_wirft()
    {
        Directory.CreateDirectory(_directory);
        File.WriteAllText(_path, "{ kaputt");

        Assert.Throws<InvalidDataException>(() => new SettingsStore(_path).Load());
    }

    [Fact]
    public void Fehlende_Felder_bekommen_Defaults()
    {
        Directory.CreateDirectory(_directory);
        File.WriteAllText(_path, """{ "schemaVersion": 1, "maxTopics": 9, "schedule": { "time": "05:15" } }""");

        var loaded = new SettingsStore(_path).Load();

        Assert.Equal(9, loaded.MaxTopics);
        Assert.Equal("05:15", loaded.Schedule.Time);
        Assert.Equal(60, loaded.Schedule.LeadMinutes);
        Assert.Equal("standard", loaded.Claude.Profile);
    }

    [Fact]
    public void Datei_ohne_Schema_Version_wird_als_Version_1_gelesen()
    {
        Directory.CreateDirectory(_directory);
        File.WriteAllText(_path, """{ "maxTopics": 5 }""");

        var loaded = new SettingsStore(_path).Load();

        Assert.Equal(1, loaded.SchemaVersion);
        Assert.Equal(5, loaded.MaxTopics);
    }

    [Fact]
    public void Neuere_Schema_Version_wird_abgelehnt()
    {
        Directory.CreateDirectory(_directory);
        File.WriteAllText(_path, """{ "schemaVersion": 2 }""");

        Assert.Throws<InvalidDataException>(() => new SettingsStore(_path).Load());
    }
}
