using System.Text.Json;
using NewsPlug.Core.Bridge;

namespace NewsPlug.Core.Tests.Bridge;

public sealed class BridgePayloadTests
{
    [Fact]
    public void Liest_positive_ID()
    {
        Assert.Equal(12, BridgePayload.RequireId(Parse("{\"id\":12}")));
        Assert.Equal(3, BridgePayload.RequireId(Parse("{\"runId\":3}"), "runId"));
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("{\"id\":0}")]
    [InlineData("{\"id\":-1}")]
    [InlineData("{\"id\":1.5}")]
    [InlineData("{\"id\":\"12\"}")]
    [InlineData("[12]")]
    public void Ungueltige_ID_ist_VALIDATION(string json)
    {
        var error = Assert.Throws<BridgeException>(() => BridgePayload.RequireId(Parse(json)));
        Assert.Equal(BridgeErrorCodes.Validation, error.Code);
    }

    [Fact]
    public void Fehlendes_payload_ist_VALIDATION()
    {
        Assert.Equal(BridgeErrorCodes.Validation, Assert.Throws<BridgeException>(() => BridgePayload.RequireId(null)).Code);
    }

    [Fact]
    public void Text_wird_gekuerzt_und_geprueft()
    {
        Assert.Equal("abc", BridgePayload.RequireString(Parse("{\"t\":\"  abc \"}"), "t"));
        Assert.Null(BridgePayload.OptionalString(Parse("{\"t\":\"   \"}"), "t"));
        Assert.Null(BridgePayload.OptionalString(Parse("{\"t\":null}"), "t"));
        Assert.Null(BridgePayload.OptionalString(null, "t"));
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("{\"t\":\"\"}")]
    [InlineData("{\"t\":5}")]
    [InlineData("{\"t\":\"zu lang\"}")]
    public void Ungueltiger_Text_ist_VALIDATION(string json)
    {
        var error = Assert.Throws<BridgeException>(() => BridgePayload.RequireString(Parse(json), "t", maxLength: 5));
        Assert.Equal(BridgeErrorCodes.Validation, error.Code);
    }

    [Fact]
    public void Wahrheitswert_mit_Vorgabe()
    {
        Assert.True(BridgePayload.OptionalBool(Parse("{\"b\":true}"), "b", false));
        Assert.False(BridgePayload.OptionalBool(Parse("{}"), "b", false));
        Assert.True(BridgePayload.OptionalBool(Parse("{\"b\":null}"), "b", true));
        Assert.Equal(BridgeErrorCodes.Validation, Assert.Throws<BridgeException>(() => BridgePayload.OptionalBool(Parse("{\"b\":1}"), "b", false)).Code);
    }

    [Fact]
    public void Unterobjekt()
    {
        Assert.Equal(JsonValueKind.Object, BridgePayload.OptionalObject(Parse("{\"o\":{}}"), "o")?.ValueKind);
        Assert.Null(BridgePayload.OptionalObject(Parse("{}"), "o"));
        Assert.Equal(BridgeErrorCodes.Validation, Assert.Throws<BridgeException>(() => BridgePayload.OptionalObject(Parse("{\"o\":[]}"), "o")).Code);
    }

    private static JsonElement Parse(string json) => JsonDocument.Parse(json).RootElement.Clone();
}
