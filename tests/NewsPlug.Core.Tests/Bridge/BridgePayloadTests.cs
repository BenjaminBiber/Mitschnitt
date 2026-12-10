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
    public void Liest_optionalen_Monat()
    {
        Assert.Equal("2026-03", BridgePayload.OptionalMonth(Parse("{\"month\":\"2026-03\"}")));
        Assert.Null(BridgePayload.OptionalMonth(null));
        Assert.Null(BridgePayload.OptionalMonth(Parse("{}")));
        Assert.Null(BridgePayload.OptionalMonth(Parse("{\"month\":null}")));
    }

    [Theory]
    [InlineData("{\"month\":\"2026-13\"}")]
    [InlineData("{\"month\":\"2026-3\"}")]
    [InlineData("{\"month\":\"März\"}")]
    [InlineData("{\"month\":202603}")]
    public void Ungueltiger_Monat_ist_VALIDATION(string json)
    {
        var error = Assert.Throws<BridgeException>(() => BridgePayload.OptionalMonth(Parse(json)));
        Assert.Equal(BridgeErrorCodes.Validation, error.Code);
    }

    private static JsonElement Parse(string json) => JsonDocument.Parse(json).RootElement.Clone();
}
