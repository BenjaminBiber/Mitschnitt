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
    public void Liest_optionalen_Text()
    {
        Assert.Equal("C:\\P", BridgePayload.OptionalString(Parse("{\"path\":\"C:\\\\P\"}"), "path"));
        Assert.Null(BridgePayload.OptionalString(Parse("{\"path\":null}"), "path"));
        Assert.Null(BridgePayload.OptionalString(Parse("{}"), "path"));
        Assert.Null(BridgePayload.OptionalString(null, "path"));
        Assert.Equal(BridgeErrorCodes.Validation,
            Assert.Throws<BridgeException>(() => BridgePayload.OptionalString(Parse("{\"path\":1}"), "path")).Code);
    }

    private static JsonElement Parse(string json) => JsonDocument.Parse(json).RootElement.Clone();
}
