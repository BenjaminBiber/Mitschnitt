using System.Net;
using System.Text.Json;
using Mitschnitt.Core.Settings;
using Mitschnitt.Core.Speech;
using Mitschnitt.Core.Storage.Repositories;
using Mitschnitt.Core.Tests.Storage;
using Mitschnitt.Core.Usage;

namespace Mitschnitt.Core.Tests.Speech;

public sealed class ElevenLabsDialogSynthesizerTests : TempDatabase
{
    private static readonly PronunciationLexicon Lexicon = new([new Pronunciation { Term = "Claude", Spoken = "Klohd" }]);

    private readonly UsageLedger _ledger;

    public ElevenLabsDialogSynthesizerTests()
    {
        _ledger = new UsageLedger(
            new UsageLedgerRepository(Database), new ClaudeCallRepository(Database), new LimitPolicy(new LimitSettings()), TimeProvider.System);
    }

    private static readonly IReadOnlyList<DialogueTurn> Chunk =
    [
        new(DialogueSpeaker.A, "[excited] Claude kann jetzt mehr."),
        new(DialogueSpeaker.B, "Wirklich?"),
    ];

    private ElevenLabsDialogSynthesizer Create(FakeHttpHandler handler, SpeechStyle style = SpeechStyle.Lively, string? key = "geheim") =>
        new(new HttpClient(handler), () => key, new SpeechSettings { Style = style }, Lexicon, _ledger);

    private static HttpResponseMessage Audio(byte[] mp3, string? cost)
    {
        var response = new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(mp3) };
        if (cost is not null)
            response.Headers.Add("character-cost", cost);
        return response;
    }

    [Fact]
    public async Task Sendet_Dialog_mit_Aussprache_und_bucht_character_cost()
    {
        var mp3 = Mp3Fixture.Frames(2, 0x33);
        var handler = new FakeHttpHandler(_ => Audio(mp3, "17"));

        var result = await Create(handler).SynthesizeAsync(Chunk, runId: null, TestContext.Current.CancellationToken);

        Assert.Equal(mp3, result.Mp3);
        Assert.Equal(17, result.Credits);
        Assert.Equal(17, _ledger.Used(UsageService.Elevenlabs));

        var (request, body) = Assert.Single(handler.Requests);
        Assert.Equal(HttpMethod.Post, request.Method);
        Assert.Equal("/v1/text-to-dialogue", request.RequestUri!.AbsolutePath);
        Assert.Contains("output_format=mp3_44100_128", request.RequestUri.Query);
        Assert.Equal("geheim", Assert.Single(request.Headers.GetValues("xi-api-key")));

        var json = JsonDocument.Parse(body).RootElement;
        Assert.Equal("eleven_v3", json.GetProperty("model_id").GetString());
        Assert.Equal(0, json.GetProperty("settings").GetProperty("stability").GetDouble());
        var inputs = json.GetProperty("inputs");
        Assert.Equal("[excited] Klohd kann jetzt mehr.", inputs[0].GetProperty("text").GetString());
        Assert.Equal("6IEvIqBOPOMUc5HwR9sQ", inputs[0].GetProperty("voice_id").GetString());
        Assert.Equal("DEZHhPbmb8LVZmWufkCh", inputs[1].GetProperty("voice_id").GetString());

        // Das Skript selbst behält die Originalschreibweise.
        Assert.Equal("[excited] Claude kann jetzt mehr.", Chunk[0].Text);
    }

    [Theory]
    [InlineData(SpeechStyle.Natural, 0.5)]
    [InlineData(SpeechStyle.Neutral, null)]
    public async Task Stability_je_Sprechweise(SpeechStyle style, double? expected)
    {
        var handler = new FakeHttpHandler(_ => Audio(Mp3Fixture.Frames(1, 1), "5"));

        await Create(handler, style).SynthesizeAsync(Chunk, cancellationToken: TestContext.Current.CancellationToken);

        var json = JsonDocument.Parse(handler.Requests[0].Body).RootElement;
        if (expected is null)
            Assert.False(json.TryGetProperty("settings", out _));
        else
            Assert.Equal(expected.Value, json.GetProperty("settings").GetProperty("stability").GetDouble());
    }

    [Fact]
    public async Task Ohne_character_cost_werden_gesendete_Zeichen_gebucht()
    {
        var handler = new FakeHttpHandler(_ => Audio(Mp3Fixture.Frames(1, 1), null));

        var result = await Create(handler).SynthesizeAsync(Chunk, cancellationToken: TestContext.Current.CancellationToken);

        var sent = "[excited] Klohd kann jetzt mehr.".Length + "Wirklich?".Length;
        Assert.Equal(sent, result.Credits);
        Assert.Equal(sent, _ledger.Used(UsageService.Elevenlabs));
    }

    [Fact]
    public async Task Fehler_gibt_Vormerkung_frei()
    {
        var handler = new FakeHttpHandler(_ => new HttpResponseMessage(HttpStatusCode.InternalServerError));

        await Assert.ThrowsAsync<HttpRequestException>(() => Create(handler).SynthesizeAsync(Chunk, cancellationToken: TestContext.Current.CancellationToken));

        Assert.Equal(0, _ledger.Used(UsageService.Elevenlabs));
    }

    [Fact]
    public async Task Erschoepftes_Limit_ruft_den_Dienst_nicht_auf()
    {
        _ledger.Book(_ledger.Reserve(UsageService.Elevenlabs, 1)!, 55990);
        var handler = new FakeHttpHandler(_ => Audio([], "1"));

        await Assert.ThrowsAsync<SpeechQuotaExceededException>(() => Create(handler).SynthesizeAsync(Chunk, cancellationToken: TestContext.Current.CancellationToken));

        Assert.Empty(handler.Requests);
        Assert.Equal(55990, _ledger.Used(UsageService.Elevenlabs));
    }

    [Fact]
    public async Task Ohne_Schluessel_kein_Aufruf()
    {
        var handler = new FakeHttpHandler(_ => Audio([], "1"));

        await Assert.ThrowsAsync<InvalidOperationException>(() => Create(handler, key: null).SynthesizeAsync(Chunk, cancellationToken: TestContext.Current.CancellationToken));

        Assert.Empty(handler.Requests);
    }
}
