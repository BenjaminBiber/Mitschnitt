using System.Net;
using Mitschnitt.Core.Bridge;
using Mitschnitt.Core.Speech;
using Mitschnitt.Core.Tests.Sources;

namespace Mitschnitt.Core.Tests.Speech;

public sealed class ElevenLabsVoiceCatalogTests
{
    private const string Json = """
        {"voices":[
          {"voice_id":"b2","name":"Zoe","category":"cloned","labels":{}},
          {"voice_id":"a1","name":"anna","category":"premade","labels":{"gender":"female","age":"young","accent":"german","use_case":"news"}},
          {"voice_id":"","name":"ohne ID"},
          {"name":"auch ohne ID"}
        ]}
        """;

    private static HttpResponseMessage Text(HttpStatusCode status, string body) => new(status) { Content = new StringContent(body) };

    [Fact]
    public async Task Liste_sendet_den_Schluessel_und_liefert_Stimmen_nach_Name()
    {
        var handler = new FakeHttpHandler(_ => Text(HttpStatusCode.OK, Json));
        var catalog = new ElevenLabsVoiceCatalog(new HttpClient(handler), () => "geheim");

        var voices = await catalog.ListAsync(CancellationToken.None);

        var request = handler.Requests.Single().Request;
        Assert.Equal(ElevenLabsVoiceCatalog.Endpoint, request.RequestUri);
        Assert.Equal("geheim", request.Headers.GetValues("xi-api-key").Single());
        Assert.Equal(
            [new ElevenLabsVoice("a1", "anna", "female · young · german · news", "premade"), new ElevenLabsVoice("b2", "Zoe", null, "cloned")],
            voices);
    }

    [Fact]
    public async Task Ohne_Schluessel_wird_nichts_abgerufen()
    {
        var handler = new FakeHttpHandler(_ => Text(HttpStatusCode.OK, Json));
        var catalog = new ElevenLabsVoiceCatalog(new HttpClient(handler), () => " ");

        var error = await Assert.ThrowsAsync<BridgeException>(() => catalog.ListAsync(CancellationToken.None));

        Assert.Equal(BridgeErrorCodes.Unavailable, error.Code);
        Assert.Empty(handler.Requests);
    }

    [Theory]
    [InlineData(HttpStatusCode.Unauthorized, "{}", "HTTP 401")]
    [InlineData(HttpStatusCode.OK, "kein json", "unlesbar")]
    [InlineData(HttpStatusCode.OK, "{\"stimmen\":[]}", "unlesbar")]
    public async Task Ablehnung_und_unlesbare_Antwort_werden_zu_UNAVAILABLE(HttpStatusCode status, string body, string expected)
    {
        var catalog = new ElevenLabsVoiceCatalog(new HttpClient(new FakeHttpHandler(_ => Text(status, body))), () => "geheim");

        var error = await Assert.ThrowsAsync<BridgeException>(() => catalog.ListAsync(CancellationToken.None));

        Assert.Equal(BridgeErrorCodes.Unavailable, error.Code);
        Assert.Contains(expected, error.Message);
        Assert.DoesNotContain("geheim", error.Message);
    }
}
