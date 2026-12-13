using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Mitschnitt.Core.Bridge;
using Mitschnitt.Host.Events;

namespace Mitschnitt.Host.Tests.Composition;

public sealed partial class MitschnittServicesTests
{
    [Fact]
    public void Jeder_Bridge_Typ_aus_dem_Vertrag_hat_einen_Handler()
    {
        using var host = new TestHost();
        var handled = host.Services.GetServices<IBridgeHandler>().Select(h => h.Type).ToHashSet(StringComparer.Ordinal);

        var documented = DocumentedTypes();

        Assert.NotEmpty(documented);
        var missing = documented.Where(t => !handled.Contains(t)).ToList();
        Assert.True(missing.Count == 0, "Ohne Handler: " + string.Join(", ", missing));
    }

    [Fact]
    public void Kein_Typ_hat_zwei_Handler()
    {
        using var host = new TestHost();
        var duplicates = host.Services.GetServices<IBridgeHandler>()
            .GroupBy(h => h.Type, StringComparer.Ordinal)
            .Where(g => g.Count() > 1)
            .Select(g => g.Key);

        Assert.Empty(duplicates);
    }

    [Fact]
    public void Hintergrunddienste_und_Weiterleitung_lassen_sich_bauen()
    {
        using var host = new TestHost();

        Assert.Equal(3, host.Services.GetServices<IHostedService>().Count());
        Assert.NotNull(host.Services.GetRequiredService<RunEventForwarder>());
        Assert.NotNull(host.Services.GetRequiredService<UsageEventForwarder>());
    }

    [Fact]
    public async Task Ordnerdialog_kommt_von_der_Huelle()
    {
        using var host = new TestHost();
        var dispatcher = host.Services.GetRequiredService<BridgeDispatcher>();

        var response = await dispatcher.DispatchAsync("""{"type":"projects.pickFolder","id":"r-1"}""", CancellationToken.None);

        using var json = JsonDocument.Parse(response!);
        Assert.True(json.RootElement.GetProperty("ok").GetBoolean());
        Assert.Equal("/tmp/gewaehlt", json.RootElement.GetProperty("payload").GetProperty("path").GetString());
        Assert.Equal(["Projektordner wählen"], host.Picker.Titles);
    }

    [Fact]
    public async Task Ohne_Ersatzstimme_ist_die_Stimmenliste_leer()
    {
        using var host = new TestHost();
        var dispatcher = host.Services.GetRequiredService<BridgeDispatcher>();

        var response = await dispatcher.DispatchAsync("""{"type":"speech.voices","id":"r-2"}""", CancellationToken.None);

        using var json = JsonDocument.Parse(response!);
        var payload = json.RootElement.GetProperty("payload");
        Assert.Equal(0, payload.GetProperty("windows").GetArrayLength());
        Assert.False(payload.GetProperty("elevenLabsConfigured").GetBoolean());
    }

    [Fact]
    public async Task App_Version_nennt_das_Betriebssystem()
    {
        using var host = new TestHost();
        var dispatcher = host.Services.GetRequiredService<BridgeDispatcher>();

        var response = await dispatcher.DispatchAsync("""{"type":"app.version","id":"r-3"}""", CancellationToken.None);

        using var json = JsonDocument.Parse(response!);
        var platform = json.RootElement.GetProperty("payload").GetProperty("platform").GetString();
        Assert.Equal(OperatingSystem.IsMacOS() ? "macos" : OperatingSystem.IsWindows() ? "windows" : "linux", platform);
    }

    [Fact]
    public async Task Speichern_der_Einstellungen_wendet_den_Autostart_an()
    {
        using var host = new TestHost();
        var dispatcher = host.Services.GetRequiredService<BridgeDispatcher>();
        var current = await dispatcher.DispatchAsync("""{"type":"settings.get","id":"r-4"}""", CancellationToken.None);
        var settings = System.Text.Json.Nodes.JsonNode.Parse(current!)!["payload"]!.AsObject();
        settings["autostart"] = false;

        var response = await dispatcher.DispatchAsync(
            $$"""{"type":"settings.save","id":"r-5","payload":{{settings.ToJsonString()}}}""", CancellationToken.None);

        using var json = JsonDocument.Parse(response!);
        Assert.True(json.RootElement.GetProperty("ok").GetBoolean(), response);
        Assert.False(host.LoginItem.Enabled);
    }

    /// <summary>Typen aus der ersten Spalte der Nutzdaten-Tabellen in contracts/webview-bridge.md.</summary>
    private static List<string> DocumentedTypes()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "Contracts", "webview-bridge.md");
        return [.. File.ReadLines(path)
            .Select(line => TableType().Match(line))
            .Where(match => match.Success)
            .Select(match => match.Groups[1].Value)
            .Distinct(StringComparer.Ordinal)];
    }

    [GeneratedRegex(@"^\|\s*`([a-z]+\.[a-zA-Z]+)`\s*\|")]
    private static partial Regex TableType();
}
