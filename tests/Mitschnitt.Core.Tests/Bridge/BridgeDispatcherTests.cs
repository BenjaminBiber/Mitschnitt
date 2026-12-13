using System.Text.Json;
using Mitschnitt.Core.Bridge;

namespace Mitschnitt.Core.Tests.Bridge;

public sealed class BridgeDispatcherTests
{
    [Fact]
    public async Task Bekannte_Anfrage_wird_mit_Ergebnis_beantwortet()
    {
        var dispatcher = new BridgeDispatcher([new EchoHandler()]);

        var response = await dispatcher.DispatchAsync("""{"type":"test.echo","id":"r-1","payload":{"text":"hallo"}}""", CancellationToken.None);

        using var json = JsonDocument.Parse(response!);
        var root = json.RootElement;
        Assert.Equal("test.echo.result", root.GetProperty("type").GetString());
        Assert.Equal("r-1", root.GetProperty("id").GetString());
        Assert.True(root.GetProperty("ok").GetBoolean());
        Assert.Equal("hallo", root.GetProperty("payload").GetProperty("echoedText").GetString());
        Assert.False(root.TryGetProperty("error", out _));
    }

    [Fact]
    public async Task Anfrage_ohne_Payload_erreicht_den_Handler_mit_null()
    {
        var handler = new EchoHandler();
        var dispatcher = new BridgeDispatcher([handler]);

        var response = await dispatcher.DispatchAsync("""{"type":"test.echo","id":"r-2"}""", CancellationToken.None);

        Assert.NotNull(response);
        Assert.True(handler.LastPayloadWasNull);
    }

    [Fact]
    public async Task Unbekannter_Typ_wird_ignoriert()
    {
        var dispatcher = new BridgeDispatcher([new EchoHandler()]);

        var response = await dispatcher.DispatchAsync("""{"type":"gibt.es.nicht","id":"r-3"}""", CancellationToken.None);

        Assert.Null(response);
    }

    [Theory]
    [InlineData("kein json")]
    [InlineData("[1,2]")]
    [InlineData("\"text\"")]
    [InlineData("""{"id":"r-4"}""")]
    [InlineData("""{"type":"test.echo"}""")]
    [InlineData("""{"type":42,"id":"r-5"}""")]
    [InlineData("""{"type":"test.echo","id":7}""")]
    [InlineData("""{"type":"test.echo","id":""}""")]
    public async Task Fehlerhafte_Nachricht_wird_ignoriert(string message)
    {
        var dispatcher = new BridgeDispatcher([new EchoHandler()]);

        var response = await dispatcher.DispatchAsync(message, CancellationToken.None);

        Assert.Null(response);
    }

    [Fact]
    public async Task BridgeException_wird_zum_Fehler_mit_Code()
    {
        var dispatcher = new BridgeDispatcher([new ThrowingHandler(new BridgeException(BridgeErrorCodes.Validation, "URL fehlt."))]);

        var response = await dispatcher.DispatchAsync("""{"type":"test.throw","id":"r-6"}""", CancellationToken.None);

        using var json = JsonDocument.Parse(response!);
        var root = json.RootElement;
        Assert.Equal("test.throw.result", root.GetProperty("type").GetString());
        Assert.Equal("r-6", root.GetProperty("id").GetString());
        Assert.False(root.GetProperty("ok").GetBoolean());
        Assert.Equal("VALIDATION", root.GetProperty("error").GetProperty("code").GetString());
        Assert.Equal("URL fehlt.", root.GetProperty("error").GetProperty("message").GetString());
        Assert.False(root.TryGetProperty("payload", out _));
    }

    [Fact]
    public async Task Unerwartete_Ausnahme_wird_zu_INTERNAL_ohne_Details()
    {
        var dispatcher = new BridgeDispatcher([new ThrowingHandler(new InvalidOperationException("geheimer Pfad C:\\x"))]);

        var response = await dispatcher.DispatchAsync("""{"type":"test.throw","id":"r-7"}""", CancellationToken.None);

        using var json = JsonDocument.Parse(response!);
        var error = json.RootElement.GetProperty("error");
        Assert.Equal("INTERNAL", error.GetProperty("code").GetString());
        Assert.DoesNotContain("geheimer", error.GetProperty("message").GetString());
    }

    [Fact]
    public async Task Abbruch_wird_weitergereicht()
    {
        var dispatcher = new BridgeDispatcher([new ThrowingHandler(new OperationCanceledException())]);
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => dispatcher.DispatchAsync("""{"type":"test.throw","id":"r-8"}""", cts.Token));
    }

    [Fact]
    public void Doppelte_Typen_werden_abgelehnt()
    {
        Assert.Throws<ArgumentException>(() => new BridgeDispatcher([new EchoHandler(), new EchoHandler()]));
    }

    [Fact]
    public void Ereignis_hat_Typ_und_Payload_ohne_id()
    {
        var message = BridgeDispatcher.CreateEvent("run.progress", new { RunId = 12, Step = "ANALYZE" });

        using var json = JsonDocument.Parse(message);
        var root = json.RootElement;
        Assert.Equal("run.progress", root.GetProperty("type").GetString());
        Assert.Equal(12, root.GetProperty("payload").GetProperty("runId").GetInt32());
        Assert.Equal("ANALYZE", root.GetProperty("payload").GetProperty("step").GetString());
        Assert.False(root.TryGetProperty("id", out _));
    }

    private sealed class EchoHandler : IBridgeHandler
    {
        public string Type => "test.echo";

        public bool LastPayloadWasNull { get; private set; }

        public Task<object?> HandleAsync(JsonElement? payload, CancellationToken cancellationToken)
        {
            LastPayloadWasNull = payload is null;
            var text = payload?.GetProperty("text").GetString();
            return Task.FromResult<object?>(new { EchoedText = text });
        }
    }

    private sealed class ThrowingHandler(Exception exception) : IBridgeHandler
    {
        public string Type => "test.throw";

        public Task<object?> HandleAsync(JsonElement? payload, CancellationToken cancellationToken)
        {
            return Task.FromException<object?>(exception);
        }
    }
}
