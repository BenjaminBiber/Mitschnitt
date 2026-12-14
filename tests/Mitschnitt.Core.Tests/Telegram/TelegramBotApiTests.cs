using System.Net;
using Mitschnitt.Core.Telegram;
using Mitschnitt.Core.Tests.Sources;

namespace Mitschnitt.Core.Tests.Telegram;

public sealed class TelegramBotApiTests
{
    private const string Token = "123456:ABC-geheim";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task GetMe_und_GetUpdates_lesen_Bot_und_Chats()
    {
        var handler = new FakeHttpHandler(request => request.RequestUri!.AbsolutePath.EndsWith("/getMe", StringComparison.Ordinal)
            ? FakeHttpHandler.Json("""{"ok":true,"result":{"id":1,"is_bot":true,"first_name":"Mitschnitt","username":"mitschnitt_bot"}}""")
            : FakeHttpHandler.Json("""
                {"ok":true,"result":[
                  {"update_id":10,"message":{"chat":{"id":42,"type":"private","first_name":"Ben","last_name":"B"}}},
                  {"update_id":11,"message":{"chat":{"id":-100,"type":"group","title":"Gruppe"}}},
                  {"update_id":12,"edited_message":{}}
                ]}
                """));
        var api = new TelegramBotApi(handler.Client(), () => Token);

        var bot = await api.GetMeAsync(Ct);
        var updates = await api.GetUpdatesAsync(13, Ct);

        Assert.Equal(new TelegramBot("mitschnitt_bot", "Mitschnitt", 1), bot);
        Assert.Equal($"https://api.telegram.org/bot{Token}/getMe", handler.Requests[0].RequestUri!.AbsoluteUri);
        Assert.Contains("\"offset\":13", handler.Bodies[1]);
        Assert.Equal([10L, 11L, 12L], updates.Select(u => u.UpdateId));
        Assert.Equal(new TelegramChat(42, "private", "Ben B"), updates[0].Chat);
        Assert.True(updates[0].Chat!.IsPrivate);
        Assert.Equal("Gruppe", updates[1].Chat!.Name);
        Assert.Null(updates[2].Chat);
    }

    [Fact]
    public async Task SendMessage_schickt_HTML_ohne_Linkvorschau()
    {
        var handler = new FakeHttpHandler(_ => FakeHttpHandler.Json("""{"ok":true,"result":{}}"""));
        var api = new TelegramBotApi(handler.Client(), () => Token);

        await api.SendMessageAsync(42, "<b>Hallo</b>", Ct);

        var body = handler.Bodies.Single()!;
        Assert.Contains("\"chat_id\":42", body);
        Assert.Contains("\"parse_mode\":\"HTML\"", body);
        Assert.Contains("\"is_disabled\":true", body);
        Assert.Equal(HttpMethod.Post, handler.Requests[0].Method);
    }

    [Fact]
    public async Task SendAudio_laedt_die_Datei_mit_Titel_und_Beschriftung_hoch()
    {
        var file = Path.GetTempFileName();
        try
        {
            await File.WriteAllBytesAsync(file, [1, 2, 3], Ct);
            var handler = new FakeHttpHandler(_ => FakeHttpHandler.Json("""{"ok":true,"result":{}}"""));
            var api = new TelegramBotApi(handler.Client(), () => Token);

            await api.SendAudioAsync(42, new TelegramAudio(file, "Mitschnitt 2026-12-15 – Folge.mp3", "Folge", "Mitschnitt", 372, "<b>Folge</b>"), Ct);

            var body = handler.Bodies.Single()!;
            Assert.EndsWith("/sendAudio", handler.Requests[0].RequestUri!.AbsolutePath, StringComparison.Ordinal);
            Assert.Contains("name=chat_id", body);
            Assert.Contains("372", body);
            Assert.Contains("name=parse_mode", body);
            Assert.Contains("name=audio", body);
            Assert.Contains("audio/mpeg", body);
        }
        finally
        {
            File.Delete(file);
        }
    }

    [Fact]
    public async Task Profilaufrufe_setzen_Name_Beschreibung_und_Bild()
    {
        var handler = new FakeHttpHandler(request => request.RequestUri!.AbsolutePath switch
        {
            var path when path.EndsWith("/getMyShortDescription", StringComparison.Ordinal) =>
                FakeHttpHandler.Json("""{"ok":true,"result":{"short_description":"Kurz"}}"""),
            var path when path.EndsWith("/getMyDescription", StringComparison.Ordinal) =>
                FakeHttpHandler.Json("""{"ok":true,"result":{"description":""}}"""),
            var path when path.EndsWith("/getUserProfilePhotos", StringComparison.Ordinal) =>
                FakeHttpHandler.Json("""{"ok":true,"result":{"total_count":2,"photos":[]}}"""),
            _ => FakeHttpHandler.Json("""{"ok":true,"result":true}"""),
        });
        var api = new TelegramBotApi(handler.Client(), () => Token);

        await api.SetMyNameAsync("Mitschnitt", Ct);
        Assert.Equal("Kurz", await api.GetMyDescriptionAsync(true, Ct));
        Assert.Equal("", await api.GetMyDescriptionAsync(false, Ct));
        await api.SetMyDescriptionAsync("Lang", false, Ct);
        await api.SetMyDescriptionAsync("Kurz", true, Ct);
        Assert.Equal(2, await api.CountProfilePhotosAsync(1, Ct));
        await api.SetMyProfilePhotoAsync([0xff, 0xd8, 0xff, 0xd9], Ct);

        Assert.Equal(
            ["setMyName", "getMyShortDescription", "getMyDescription", "setMyDescription", "setMyShortDescription", "getUserProfilePhotos", "setMyProfilePhoto"],
            handler.Requests.Select(r => r.RequestUri!.Segments[^1]));
        Assert.Contains("\"name\":\"Mitschnitt\"", handler.Bodies[0]);
        Assert.Contains("\"description\":\"Lang\"", handler.Bodies[3]);
        Assert.Contains("\"short_description\":\"Kurz\"", handler.Bodies[4]);
        Assert.Contains("\"user_id\":1", handler.Bodies[5]);
        var photo = handler.Bodies[6]!;
        Assert.Contains("""{"type":"static","photo":"attach://avatar"}""", photo);
        Assert.Contains("name=avatar", photo);
        Assert.Contains("image/jpeg", photo);
    }

    [Theory]
    [InlineData(HttpStatusCode.Unauthorized, """{"ok":false,"error_code":401,"description":"Unauthorized"}""", "Telegram lehnt den Bot-Token ab.")]
    [InlineData(HttpStatusCode.Forbidden, """{"ok":false,"error_code":403,"description":"Forbidden: bot was blocked by the user"}""", "Der Bot darf diesem Chat nicht schreiben – wurde er blockiert oder der Chat gelöscht?")]
    [InlineData(HttpStatusCode.BadRequest, """{"ok":false,"error_code":400,"description":"Bad Request: chat not found"}""", "Telegram hat abgelehnt (HTTP 400: Bad Request: chat not found).")]
    [InlineData(HttpStatusCode.BadGateway, "<html>", "Telegram hat eine unlesbare Antwort geschickt (sendMessage).")]
    public async Task Fehler_werden_zu_Meldungen_ohne_Token(HttpStatusCode status, string body, string expected)
    {
        var handler = new FakeHttpHandler(_ => FakeHttpHandler.Json(body, status));
        var api = new TelegramBotApi(handler.Client(), () => Token);

        var error = await Assert.ThrowsAsync<TelegramException>(() => api.SendMessageAsync(42, "x", Ct));

        Assert.Equal(expected, error.Message);
        Assert.DoesNotContain("geheim", error.Message);
    }

    [Fact]
    public async Task Nicht_erreichbar_und_ohne_Token()
    {
        var offline = new TelegramBotApi(new FakeHttpHandler(_ => throw new HttpRequestException($"bot{Token} kaputt")).Client(), () => Token);
        var missing = new TelegramBotApi(new FakeHttpHandler(_ => throw new InvalidOperationException()).Client(), () => null);
        var broken = new TelegramBotApi(new FakeHttpHandler(_ => throw new InvalidOperationException()).Client(), () => "12/../x");

        Assert.Equal("Telegram ist nicht erreichbar.", (await Assert.ThrowsAsync<TelegramException>(() => offline.GetMeAsync(Ct))).Message);
        Assert.Equal("Kein Bot-Token hinterlegt.", (await Assert.ThrowsAsync<TelegramException>(() => missing.GetMeAsync(Ct))).Message);
        Assert.Equal("Der Bot-Token hat ein ungültiges Format.", (await Assert.ThrowsAsync<TelegramException>(() => broken.GetMeAsync(Ct))).Message);
    }

    [Fact]
    public async Task Bei_429_wird_einmal_nach_der_Wartezeit_wiederholt()
    {
        var calls = 0;
        var waited = new List<TimeSpan>();
        var handler = new FakeHttpHandler(_ => ++calls == 1
            ? FakeHttpHandler.Json("""{"ok":false,"error_code":429,"description":"Too Many Requests","parameters":{"retry_after":3}}""", HttpStatusCode.TooManyRequests)
            : FakeHttpHandler.Json("""{"ok":true,"result":{}}"""));
        var api = new TelegramBotApi(handler.Client(), () => Token, (wait, _) =>
        {
            waited.Add(wait);
            return Task.CompletedTask;
        });

        await api.SendMessageAsync(42, "x", Ct);

        Assert.Equal(2, calls);
        Assert.Equal([TimeSpan.FromSeconds(3)], waited);
    }
}
