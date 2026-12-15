using Mitschnitt.Core.Bridge;
using Mitschnitt.Core.Claude;
using Mitschnitt.Core.Onboarding;
using Mitschnitt.Core.Settings;
using Mitschnitt.Core.Speech;
using Mitschnitt.Core.Storage.Repositories;
using Mitschnitt.Core.Tests.Sources;
using Mitschnitt.Core.Tests.Storage;

namespace Mitschnitt.Core.Tests.Onboarding;

public sealed class OnboardingServiceTests : TempDatabase
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), "mitschnitt-tests", Guid.NewGuid().ToString("N"));
    private readonly SettingsStore _settings;
    private readonly InterestRepository _interests;
    private readonly SourceRepository _sources;
    private readonly MemorySecretStore _secrets = new();
    private readonly OnboardingService _service;

    public OnboardingServiceTests()
    {
        Directory.CreateDirectory(_directory);
        _settings = new SettingsStore(Path.Combine(_directory, "settings.json"));
        _interests = new InterestRepository(Database);
        _sources = new SourceRepository(Database);
        _service = new OnboardingService(
            _settings, _interests, new ChannelRepository(Database), _sources, new ProjectRepository(Database), _secrets,
            key => key switch
            {
                "standard" => ClaudeProfile.Standard,
                "privat" => new ClaudeProfile("privat", @"C:\mcacc\privat\claude"),
                _ => null,
            });
    }

    private void SelectInterests(int count)
    {
        var channel = Database.AddChannel("Gewählt", active: false);
        for (var i = 1; i <= count; i++)
        {
            _interests.Add(new Interest { ChannelId = channel, Name = $"Thema {i}", Predefined = true, Selected = true });
        }

        _interests.Add(new Interest { ChannelId = channel, Name = "Abgewählt", Predefined = true, Selected = false });
    }

    private static OnboardingInput Windows => new() { ClaudeProfile = "standard", SpeechProvider = "windows" };

    [Fact]
    public void Stand_fasst_Themen_Quellen_und_Einstellungen_zusammen()
    {
        SelectInterests(2);
        _sources.Add(new Source { Type = SourceType.Feed, Value = "https://a.example/feed", Label = "A" });
        _sources.Add(new Source { Type = SourceType.Feed, Value = "https://b.example/feed", Enabled = false });
        _sources.Add(new Source { Type = SourceType.HnStories, Value = "100", Label = "Hacker News" });

        var state = _service.State();

        Assert.False(state.Completed);
        Assert.Equal(3, state.MinInterests);
        Assert.Equal(2, state.SelectedInterests);
        Assert.Equal("standard", state.ClaudeProfile);
        Assert.Equal("elevenlabs", state.SpeechProvider);
        Assert.False(state.ElevenLabsConfigured);
        Assert.Null(state.OutputFolder);
        Assert.Equal(0, state.Projects);
        Assert.Equal(
            [new OnboardingSourceGroup("HN_STORIES", 1, 1, ["Hacker News"]), new OnboardingSourceGroup("FEED", 2, 1, ["A"])],
            state.Sources,
            new SourceGroupComparer());
    }

    [Theory]
    [InlineData(0, "bisher sind 0 Themen")]
    [InlineData(1, "bisher ist 1 Thema")]
    [InlineData(2, "bisher sind 2 Themen")]
    public void Weniger_als_drei_Themen_verhindern_den_Abschluss(int selected, string message)
    {
        SelectInterests(selected);

        var error = Assert.Throws<BridgeException>(() => _service.Complete(Windows));

        Assert.Equal(BridgeErrorCodes.Validation, error.Code);
        Assert.Contains("mindestens 3 Themen", error.Message);
        Assert.Contains(message, error.Message);
        Assert.False(_settings.Load().OnboardingCompleted);
    }

    [Fact]
    public void Abschluss_speichert_Konto_Stimme_und_Ordner()
    {
        SelectInterests(3);

        var state = _service.Complete(new OnboardingInput { ClaudeProfile = "privat", SpeechProvider = "windows", OutputFolder = _directory });

        Assert.True(state.Completed);
        var saved = _settings.Load();
        Assert.True(saved.OnboardingCompleted);
        Assert.Equal("privat", saved.Claude.Profile);
        Assert.Equal(SpeechProvider.Windows, saved.Speech.Provider);
        Assert.Equal(_directory, saved.OutputFolder);
    }

    [Fact]
    public void Unbekanntes_Konto_wird_abgelehnt()
    {
        SelectInterests(3);

        var error = Assert.Throws<BridgeException>(() => _service.Complete(Windows with { ClaudeProfile = "fehlt" }));

        Assert.Equal(BridgeErrorCodes.Validation, error.Code);
        Assert.Contains("„fehlt“", error.Message);
    }

    [Fact]
    public void Fehlender_Ausgabeordner_wird_abgelehnt()
    {
        SelectInterests(3);

        var error = Assert.Throws<BridgeException>(() => _service.Complete(Windows with { OutputFolder = Path.Combine(_directory, "fehlt") }));

        Assert.Contains("Ausgabeordner existiert nicht", error.Message);
        Assert.False(_settings.Load().OnboardingCompleted);
    }

    [Fact]
    public void ElevenLabs_braucht_einen_Schluessel_und_speichert_ihn_nur_im_Tresor()
    {
        SelectInterests(3);
        var withoutKey = Assert.Throws<BridgeException>(() => _service.Complete(Windows with { SpeechProvider = "elevenlabs" }));
        Assert.Contains("Schlüssel", withoutKey.Message);

        var state = _service.Complete(Windows with { SpeechProvider = "elevenlabs", ElevenLabsKey = "  sk-123  " });

        Assert.True(state.ElevenLabsConfigured);
        Assert.Equal("elevenlabs", state.SpeechProvider);
        Assert.Equal("sk-123", _secrets.Get(ElevenLabsDialogSynthesizer.SecretService));
        Assert.DoesNotContain("sk-123", File.ReadAllText(Path.Combine(_directory, "settings.json")));
    }

    [Fact]
    public void Unbekannter_Sprachdienst_wird_abgelehnt()
    {
        SelectInterests(3);

        var error = Assert.Throws<BridgeException>(() => _service.Complete(Windows with { SpeechProvider = "piper" }));

        Assert.Equal(BridgeErrorCodes.Validation, error.Code);
    }

    private sealed class SourceGroupComparer : IEqualityComparer<OnboardingSourceGroup>
    {
        public bool Equals(OnboardingSourceGroup? x, OnboardingSourceGroup? y) =>
            x is not null && y is not null && x.Type == y.Type && x.Total == y.Total && x.Enabled == y.Enabled && x.Labels.SequenceEqual(y.Labels);

        public int GetHashCode(OnboardingSourceGroup obj) => obj.Type.GetHashCode(StringComparison.Ordinal);
    }
}
