using System.Text.Json;
using Mitschnitt.Core.Abstractions;
using Mitschnitt.Core.Bridge;
using Mitschnitt.Core.Settings;

namespace Mitschnitt.Core.Tests.Settings;

public sealed class SecretsEditorTests
{
    private readonly MemorySecretStore _store = new();
    private readonly SecretsEditor _editor;

    public SecretsEditorTests()
    {
        _editor = new SecretsEditor(_store);
    }

    [Fact]
    public void Status_nennt_alle_Dienste_nur_mit_hinterlegt_ja_nein()
    {
        _store.Set("x", "token-123");

        var status = _editor.Status();

        Assert.Equal(["elevenlabs", "x", "reddit-client-id", "reddit-client-secret", "github", "telegram"], status.Select(s => s.Service));
        Assert.True(status.Single(s => s.Service == "x").IsSet);
        Assert.False(status.Single(s => s.Service == "elevenlabs").IsSet);
        Assert.DoesNotContain("token-123", JsonSerializer.Serialize(status));
    }

    [Fact]
    public void Set_hinterlegt_den_Wert_und_gibt_ihn_nicht_zurueck()
    {
        var entry = _editor.Set(Parse("{\"service\":\"elevenlabs\",\"value\":\"  sk-geheim  \"}"));

        Assert.True(entry.IsSet);
        Assert.Equal("sk-geheim", _store.Get("elevenlabs"));
        Assert.DoesNotContain("sk-geheim", JsonSerializer.Serialize(entry));
    }

    [Theory]
    [InlineData("{\"service\":\"anthropic\",\"value\":\"sk\"}")]
    [InlineData("{\"service\":\"elevenlabs\",\"value\":\"  \"}")]
    [InlineData("{\"service\":\"elevenlabs\"}")]
    [InlineData("{\"value\":\"sk\"}")]
    [InlineData("{\"service\":\"elevenlabs\",\"value\":\"a\\nb\"}")]
    public void Set_lehnt_Ungueltiges_ab(string json)
    {
        var error = Assert.Throws<BridgeException>(() => _editor.Set(Parse(json)));

        Assert.Equal(BridgeErrorCodes.Validation, error.Code);
        Assert.Empty(_store.Values);
    }

    [Fact]
    public void Clear_entfernt_den_Wert()
    {
        _store.Set("github", "ghp");

        var entry = _editor.Clear(Parse("{\"service\":\"github\"}"));

        Assert.False(entry.IsSet);
        Assert.False(_store.Has("github"));
        Assert.Equal(BridgeErrorCodes.Validation, Assert.Throws<BridgeException>(() => _editor.Clear(Parse("{\"service\":\"nix\"}"))).Code);
    }

    private static JsonElement Parse(string json) => JsonDocument.Parse(json).RootElement.Clone();

    private sealed class MemorySecretStore : ISecretStore
    {
        public Dictionary<string, string> Values { get; } = [];

        public string? Get(string service) => Values.GetValueOrDefault(service);

        public bool Has(string service) => Values.ContainsKey(service);

        public void Set(string service, string value) => Values[service] = value;

        public void Clear(string service) => Values.Remove(service);
    }
}
