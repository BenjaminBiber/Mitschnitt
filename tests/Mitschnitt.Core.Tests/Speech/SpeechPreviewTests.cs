using System.Net;
using System.Text.Json;
using Microsoft.Extensions.Time.Testing;
using Mitschnitt.Core.Bridge;
using Mitschnitt.Core.Settings;
using Mitschnitt.Core.Speech;
using Mitschnitt.Core.Storage.Repositories;
using Mitschnitt.Core.Tests.Storage;

namespace Mitschnitt.Core.Tests.Speech;

public sealed class SpeechPreviewTests : TempDatabase, IDisposable
{
    private readonly string _media = Path.Combine(Path.GetTempPath(), "mitschnitt-preview-" + Guid.NewGuid().ToString("N"));
    private readonly SettingsStore _settings;
    private readonly PronunciationRepository _pronunciations;
    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 12, 10, 8, 0, 0, TimeSpan.Zero));
    private readonly RecordingSynthesizer _synthesizer = new();
    private SpeechSettings? _usedSpeech;
    private PronunciationLexicon? _usedLexicon;

    public SpeechPreviewTests()
    {
        _settings = new SettingsStore(Path.Combine(_media, "settings.json"));
        _pronunciations = new PronunciationRepository(Database);
    }

    void IDisposable.Dispose()
    {
        if (Directory.Exists(_media))
        {
            Directory.Delete(_media, recursive: true);
        }

        Dispose();
    }

    private SpeechPreview CreatePreview() => new(_settings, _pronunciations, (speech, lexicon) =>
    {
        _usedSpeech = speech;
        _usedLexicon = lexicon;
        return _synthesizer;
    }, _media, _time);

    [Fact]
    public async Task Spricht_den_Text_mit_beiden_Stimmen_und_legt_die_MP3_im_Medienordner_ab()
    {
        _pronunciations.Add(new Pronunciation { Term = "Claude", Spoken = "Klod" });

        var result = await CreatePreview().CreateAsync(Parse("{\"text\":\"Hallo Claude\"}"), CancellationToken.None);

        Assert.Equal("https://media.mitschnitt.invalid/preview/probe-20261210-080000000.mp3", result.AudioUrl);
        Assert.Equal("elevenlabs", result.Provider);
        Assert.Equal(24, result.Credits);
        Assert.Equal([DialogueSpeaker.A, DialogueSpeaker.B], _synthesizer.Turns.Select(t => t.Speaker));
        Assert.All(_synthesizer.Turns, t => Assert.Equal("Hallo Claude", t.Text));
        Assert.Equal("Hallo Klod", _usedLexicon!.Apply("Hallo Claude"));
        Assert.Equal([1, 2, 3], File.ReadAllBytes(Path.Combine(_media, "preview", "probe-20261210-080000000.mp3")));
    }

    [Fact]
    public async Task Ungespeicherte_Stimmen_aus_der_Anfrage_gelten_und_nur_die_juengste_Probe_bleibt()
    {
        var preview = CreatePreview();
        await preview.CreateAsync(Parse("{\"text\":\"Eins\"}"), CancellationToken.None);
        _time.Advance(TimeSpan.FromSeconds(1));

        var result = await preview.CreateAsync(
            Parse("{\"text\":\"Zwei\",\"speech\":{\"provider\":\"windows\",\"voiceA\":\" a \",\"voiceB\":\"b\"}}"), CancellationToken.None);

        Assert.Equal("windows", result.Provider);
        Assert.Equal(SpeechProvider.Windows, _usedSpeech!.Provider);
        Assert.Equal("a", _usedSpeech.VoiceA);
        Assert.Single(Directory.GetFiles(Path.Combine(_media, "preview")));
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("{\"text\":\"   \"}")]
    [InlineData("{\"text\":\"x\",\"speech\":{\"provider\":\"radio\"}}")]
    [InlineData("{\"text\":\"x\",\"speech\":{\"voiceA\":\"\"}}")]
    public async Task Ungueltige_Anfrage_ist_VALIDATION(string json)
    {
        var error = await Assert.ThrowsAsync<BridgeException>(() => CreatePreview().CreateAsync(Parse(json), CancellationToken.None));

        Assert.Equal(BridgeErrorCodes.Validation, error.Code);
        Assert.Empty(_synthesizer.Turns);
    }

    [Fact]
    public async Task Zu_langer_Text_ist_VALIDATION()
    {
        var json = JsonSerializer.Serialize(new { text = new string('a', SpeechPreview.MaxTextLength + 1) });

        var error = await Assert.ThrowsAsync<BridgeException>(() => CreatePreview().CreateAsync(Parse(json), CancellationToken.None));

        Assert.Equal(BridgeErrorCodes.Validation, error.Code);
    }

    [Theory]
    [InlineData("quota", "Monatslimit")]
    [InlineData("setup", "nicht eingerichtet")]
    [InlineData("http", "HTTP 401")]
    [InlineData("empty", "keinen sprechbaren Text")]
    public async Task Fehler_des_Sprachdienstes_sind_UNAVAILABLE(string failure, string message)
    {
        _synthesizer.Failure = failure;

        var error = await Assert.ThrowsAsync<BridgeException>(() => CreatePreview().CreateAsync(Parse("{\"text\":\"Hallo\"}"), CancellationToken.None));

        Assert.Equal(BridgeErrorCodes.Unavailable, error.Code);
        Assert.Contains(message, error.Message);
        Assert.False(Directory.Exists(Path.Combine(_media, "preview")) && Directory.EnumerateFiles(Path.Combine(_media, "preview")).Any());
    }

    private static JsonElement Parse(string json) => JsonDocument.Parse(json).RootElement.Clone();

    private sealed class RecordingSynthesizer : ISpeechSynthesizer
    {
        public List<DialogueTurn> Turns { get; } = [];

        public string? Failure { get; set; }

        public Task<SpeechChunkResult> SynthesizeAsync(IReadOnlyList<DialogueTurn> chunk, long? runId = null, CancellationToken cancellationToken = default)
        {
            return Failure switch
            {
                "quota" => throw new SpeechQuotaExceededException("Limit"),
                "setup" => throw new InvalidOperationException("ElevenLabs ist nicht eingerichtet."),
                "http" => throw new HttpRequestException("Unauthorized", null, HttpStatusCode.Unauthorized),
                "empty" => Task.FromResult(new SpeechChunkResult([], 0)),
                _ => Record(chunk),
            };
        }

        private Task<SpeechChunkResult> Record(IReadOnlyList<DialogueTurn> chunk)
        {
            Turns.AddRange(chunk);
            return Task.FromResult(new SpeechChunkResult([1, 2, 3], chunk.Sum(t => t.Text.Length)));
        }
    }
}
