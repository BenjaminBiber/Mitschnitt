using System.Text.Json;
using Mitschnitt.Desktop.Shell;

namespace Mitschnitt.Desktop.Tests.Shell;

public sealed class WebViewBridgeTests
{
    [Fact]
    public void Nachricht_geht_als_JSON_Zeichenkette_an_die_Empfangsfunktion()
    {
        var script = WebViewBridge.ReceiveScript("""{"type":"status.changed","payload":{"enabled":true}}""");

        Assert.StartsWith("window.__mitschnittReceive(\"", script, StringComparison.Ordinal);
        Assert.EndsWith("\")", script, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("\"); alert(1); (\"")]
    [InlineData("</script><script>alert(1)</script>")]
    [InlineData("Zeile\u2028Trenner\u2029Absatz")]
    [InlineData("`${alert(1)}`")]
    public void Sonderzeichen_brechen_nicht_aus_der_Zeichenkette_aus(string text)
    {
        var json = JsonSerializer.Serialize(new { type = "x", payload = text });
        var script = WebViewBridge.ReceiveScript(json);
        var literal = script["window.__mitschnittReceive(".Length..^1];

        // Das Argument ist genau eine JSON-Zeichenkette, die wieder die Nachricht ergibt.
        Assert.Equal(json, JsonSerializer.Deserialize<string>(literal));
        Assert.DoesNotContain('<', literal);
        Assert.DoesNotContain('\u2028', literal);
        Assert.DoesNotContain('\u2029', literal);
        Assert.DoesNotContain('`', literal);
    }
}
